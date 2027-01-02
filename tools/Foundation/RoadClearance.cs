using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FormosaMeridian.Foundation;
using V=System.Numerics.Vector2;

// Offline geometric regression. Project the fleet envelope onto the submitted
// road triangles rather than deriving another road shape from the lane widths.
static class RoadClearance
{
    const float Step=.15f;
    static int Cell(float x) => (int)MathF.Floor(x/3);
    static float Cross(V a,V b) => a.X*b.Y-a.Y*b.X;

    sealed class Pavement
    {
        readonly Dictionary<(int,int),List<(V a,V b,V c,bool asphalt)>> cells=new();

        public Pavement(RoadGeometry mesh)
        {
            for(int i=0;i<mesh.Indices.Count;i+=3)
            {
                var v=mesh.Vertices[mesh.Indices[i]];
                // Test both layers. Junction fill also extends under islands.
                if(v.Finish!=1 && v.Finish!=2 && v.Finish!=3 &&
                    v.Rgb!=0xd4cbb8 && v.Rgb!=0x807968) continue;
                V a=v.Point,b=mesh.Vertices[mesh.Indices[i+1]].Point,c=mesh.Vertices[mesh.Indices[i+2]].Point;
                if(Math.Abs(Cross(b-a,c-a))<1e-6f) continue;
                V lo=V.Min(a,V.Min(b,c)),hi=V.Max(a,V.Max(b,c));
                for(int x=Cell(lo.X);x<=Cell(hi.X);x++)
                for(int y=Cell(lo.Y);y<=Cell(hi.Y);y++)
                {
                    if(!cells.TryGetValue((x,y),out var list)) cells[(x,y)]=list=new();
                    list.Add((a,b,c,v.Finish==1));
                }
            }
        }

        public bool Contains(V p)
        {
            if(!cells.TryGetValue((Cell(p.X),Cell(p.Y)),out var list)) return false;
            bool found=false;
            foreach(var (a,b,c,asphalt) in list)
            {
                float u=Cross(b-a,p-a),v=Cross(c-b,p-b),w=Cross(a-c,p-c);
                if(Math.Min(u,Math.Min(v,w))<-.0001f && Math.Max(u,Math.Max(v,w))>.0001f) continue;
                if(!asphalt) return false;
                found=true;
            }
            return found;
        }
    }

    public static void Check(bool skew)
    {
        int paths=0,junctions=0;
        long poses=0;
        var table=new float[CrossingPath.Samples];
        var fixture=new RegionMap();
        var mesh=new RoadGeometry(fixture);
        for(int count=3;count<=10;count++)
        {
            var net=new RoadNetwork((x,y)=>10);
            for(int i=0;i<count;i++)
            {
                float a=2*MathF.PI*i/count;
                Add(net,V.Zero,new V(MathF.Cos(a),MathF.Sin(a))*200,
                    count==4 || count==6 ? RoadKind.Boulevard : RoadKind.Avenue);
            }
            CheckBoth(net,V.Zero,true);
        }

        // A fifth alley branching from the crossing of an avenue and an alley.
        // Include a 30 degree angle snap and the tight end of the available fan.
        foreach(int degrees in new[]{18,30,34,60})
        {
            var net=new RoadNetwork((x,y)=>10);
            Add(net,-110*V.UnitX,110*V.UnitX,RoadKind.Avenue);
            Add(net,-59*V.UnitY,59*V.UnitY,RoadKind.Alley);
            float a=degrees*MathF.PI/180;
            Add(net,V.Zero,83.5f*new V(MathF.Sin(a),-MathF.Cos(a)),RoadKind.Alley);
            CheckBoth(net,V.Zero,false);
        }

        // Construction may reject an arm or a conversion. Test every accepted layout.
        if(skew)
        for(int seed=1;seed<=350;seed++)
        {
            var random=new Random(seed);
            var n=random.Next(3,9);
            var net=new RoadNetwork((x,y)=>10);
            for(int i=0;i<n;i++)
            {
                float a=2*MathF.PI*(i+((float)random.NextDouble()-.5f)*.7f)/n;
                int type=random.Next(seed%3==0?0:1,4);
                float len=random.Next(42,180);
                var path=new RoadPath();
                var d=new V(MathF.Cos(a),MathF.Sin(a));
                V? middle=seed%4==0 ? d*len*.5f+new V(d.Y,-d.X)*(float)(random.NextDouble()-.5f)*len*.35f:null;
                path.Trace(V.Zero,middle,d*len,(RoadKind)type,0);
                net.Build(path);
            }
            var node=net.JunctionNear(V.Zero,1);
            if(node==null)continue;
            try
            {
                Visit(net,node);
                if(net.ToggleRoundabout(node)) Visit(net,node);
            }
            catch(Exception e)
            {
                throw new InvalidOperationException($"Skew junction seed {seed}",e);
            }
        }

        // Stop-controlled T, compact streets and mixed-width transitions.
        foreach(var kind in new[]{RoadKind.Street,RoadKind.Alley,RoadKind.Avenue})
        foreach(int count in new[]{3,4})
        {
            var net=new RoadNetwork((x,y)=>10);
            for(int i=0;i<count;i++)
            {
                var d=i==0 ? V.UnitX : i==1 ? V.UnitY : i==2 ? -V.UnitX : -V.UnitY;
                Add(net,V.Zero,170*d,kind==RoadKind.Avenue ? (RoadKind)i : kind);
            }
            CheckBoth(net,V.Zero,kind==RoadKind.Street);
        }
        var local=new RoadNetwork((x,y)=>10);
        Add(local,-150*V.UnitX,150*V.UnitX,RoadKind.Street);
        Add(local,V.Zero,160*V.UnitY,RoadKind.Alley);
        CheckBoth(local,V.Zero,false);

        foreach(var map in new[]{CityMap.Touqian,CityMap.Keelung,CityMap.Tamsui})
        {
            var city=new CityAtlas(key=>File.ReadAllBytes(Path.Combine("Assets","Resources","Atlas",key+".bytes"))).Open(map);
            var net=city.Roads;
            mesh=new RoadGeometry(city.Terrain);
            city.Terrain.Grade(net,true);
            foreach(var node in net.Nodes)
                if(node.Degree>=3) CheckBoth(net,node.Point,node.Degree==4 || map==CityMap.Touqian);
            if(map!=CityMap.Touqian) continue;
            // Branch just before the curved avenue becomes the straight
            // south entrance. Check every legal movement on both surfaces.
            foreach(var seam in new[]{new V(-64,-904),new V(-592,-864)})
            {
                var curve=net.Paths.Single(p=>p.At(p.Length)==seam);
                if(skew) SweepForks(net,curve);
                foreach(int metres in new[]{29,36,44,50})
                {
                    V fork=curve.At(curve.Length-metres);
                    Add(net,fork,fork+new V(-110,176),RoadKind.Boulevard);
                    city.Terrain.Grade(net,true);
                    CheckBoth(net,fork,true);
                    if(!net.Undo()) throw new InvalidOperationException("Cannot remove south branch");
                }
            }
            foreach(int y in new[]{97,155})
            {
                Add(net,TrafficExample.TouqianEast,new V(842,y),RoadKind.Avenue);
                city.Terrain.Grade(net,true);
                CheckBoth(net,TrafficExample.TouqianEast,true);
                if(!net.Undo()) throw new InvalidOperationException("Cannot remove fifth arm");
            }
            // Skew four-arm fan at the south end, five-arm fan across the river.
            V south=new V(104,-578),north=new V(-160,620);
            Add(net,south,north,RoadKind.Boulevard);
            city.Terrain.Grade(net,true);
            CheckBoth(net,south,true);
            CheckBoth(net,north,true);
            if(!net.Undo()) throw new InvalidOperationException("Cannot remove diagonal link");
            // Two close side streets produce the large six-arm planting bed.
            var east=TrafficExample.TouqianEast;
            foreach(var (degrees,length) in new[]{(-15,246),(-1,230)})
            {
                float a=degrees*MathF.PI/180;
                Add(net,east,east+new V(MathF.Cos(a),MathF.Sin(a))*length,RoadKind.Street);
            }
            city.Terrain.Grade(net,true);
            CheckBoth(net,east,true);
        }
        Console.WriteLine($"PASS {paths} paths in {junctions} junction configurations, {poses} poses, nine pavement samples per pose");

        void CheckBoth(RoadNetwork net,V centre,bool convert)
        {
            var node=net.JunctionNear(centre,1) ?? throw new InvalidOperationException("Missing junction");
            Visit(net,node);
            if(!convert) return;
            if(!net.ToggleRoundabout(node)) throw new InvalidOperationException($"Cannot convert {centre}");
            Visit(net,node);
            if(!net.Undo()) throw new InvalidOperationException("Cannot undo conversion");
        }

        void Visit(RoadNetwork net,RoadNode node)
        {
            var routes=new TrafficRoutes(net);
            mesh.Render(net,false);
            var surface=new Pavement(mesh);
            junctions++;
            foreach(int i in net.Incident(node))
            foreach(int j in net.Incident(node))
            {
                if(i==j) continue;
                var from=routes.Lanes[net.Edges[i].To==node ? 2*i : 2*i+1];
                var to=routes.Lanes[net.Edges[j].From==node ? 2*j : 2*j+1];
                var turn=RoadApproach.Classify(from.Heading(from.Edge.Length),to.Heading(0));
                for(int lane=0;lane<from.LaneCount;lane++)
                for(int exit=0;exit<to.LaneCount;exit++)
                {
                    if(from.LaneCount>1 && (lane==0 && turn==Movements.Right || lane==1 && turn==Movements.Left)) continue;
                    var path=new CrossingPath(from,lane,to,exit,node);
                    float length=path.Measure(table,0);
                    if(!float.IsFinite(length) || length<=0) throw new InvalidOperationException("Invalid path");
                    int steps=(int)MathF.Ceiling(length/Step);
                    paths++;
                    for(int k=0;k<=steps;k++)
                    {
                        float d=length*(k/(float)steps);
                        V p=path.Sample(d,table,0,out var f);
                        V r=new V(f.Y,-f.X);
                        poses++;
                        for(int x=-1;x<=1;x++)
                        for(int y=-1;y<=1;y++)
                        {
                            V body=p+f*(x*TrafficReplay.Length)+r*(y*TrafficReplay.Width);
                            if(!surface.Contains(body))
                                throw new InvalidOperationException($"Off pavement at {body} near {node.Point}, " +
                                    $"{node.Degree} arms, {node.CircleLanes} rings, {i}.{lane} to {j}.{exit}, {d:F2}/{length:F2} m");
                        }
                    }
                }
            }
        }
    }

    // Sweep the former false-rejection interval separately from the more
    // expensive nine-point vehicle checks above. Some spokes cannot be built
    // at all. Every one that does fit here must allow a roundabout.
    static void SweepForks(RoadNetwork net,RoadPath curve)
    {
        var path=new RoadPath();
        int converted=0,blocked=0;
        foreach(var kind in new[]{RoadKind.Street,RoadKind.Avenue,RoadKind.Boulevard})
        foreach(int angle in new[]{22,40,55,115,122,128,140,155,171})
        foreach(bool reverse in new[]{true,false})
        for(int d=29;d<=50;d++)
        {
            float a=angle*MathF.PI/180;
            V fork=curve.At(curve.Length-d),end=fork+new V(MathF.Cos(a),MathF.Sin(a))*200;
            path.Trace(reverse ? end : fork,null,reverse ? fork : end,kind,0);
            if(net.Build(path)!=RoadError.None) { blocked++; continue; }
            var node=net.JunctionNear(fork,1);
            if(node?.Degree!=3 || !net.ToggleRoundabout(node) || !net.Undo() || !net.Undo())
                throw new InvalidOperationException($"South fork {fork}, {kind} {angle} degrees, reversed={reverse}");
            converted++;
        }
        if(converted==0) throw new InvalidOperationException("No buildable south forks");
        Console.WriteLine($"PASS {curve.At(curve.Length)}: {converted} forks converted and undone, {blocked} roads rejected");
    }

    static void Add(RoadNetwork net,V a,V b,RoadKind kind)
    {
        var path=new RoadPath();
        path.Trace(a,null,b,kind,0);
        var error=net.Build(path);
        if(error!=RoadError.None) throw new InvalidOperationException($"Cannot build {a} to {b}: {error}");
    }
}
