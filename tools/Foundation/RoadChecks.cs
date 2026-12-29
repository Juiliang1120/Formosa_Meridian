using System;
using System.IO;
using System.IO.Compression;
using System.Globalization;
using FormosaMeridian.Foundation;

static class RoadChecks
{
    static byte[] Survey(string key) => File.ReadAllBytes(Path.Combine("Assets","Resources","Atlas",key+".bytes"));

    public static void CheckRecorder()
    {
        var map=new CityAtlas(Survey).Terrain(CityMap.Touqian);
        var tool=new RoadDrawing(map) { Trace=new RoadTrace(CityMap.Touqian,false) };
        tool.Command("road");
        tool.PointAt(new System.Numerics.Vector2(500,600),4,true);
        Func<System.Numerics.Vector2,int,float> pixels=(_,_)=>1;
        void Preview(int i) => tool.PointAt(new System.Numerics.Vector2(655+i%60,600.25f),4,false,pixels);
        for(int i=0;i<120;i++) Preview(i);
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<500;i++) Preview(i);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        if(bytes!=0 || tool.Trace.Count!=3 || tool.Error!=RoadError.None)
            throw new InvalidOperationException($"Recording preview allocated {bytes} B or retained extra inputs");
        Console.WriteLine($"PASS 500 recorded previews, {tool.Trace.Count} retained inputs, {bytes} B");
    }

    // Read Player reports directly. No archive entry is extracted to disk.
    static int Replay(string path)
    {
        int total=0,failed=0;
        void Check(string name,Stream stream,long length,bool verbose)
        {
            total++;
            using var reader=new StreamReader(stream);
            try
            {
                if(length>8*1024*1024) throw new InvalidDataException("Oversized road trace");
                int count=RoadTrace.Replay(reader,Survey,verbose ? Console.Out : null);
                Console.WriteLine($"MATCH {name} · {count} recorded road inputs");
            }
            catch(Exception e)
            {
                failed++;
                Console.Error.WriteLine($"MISMATCH {name} · {e.Message}");
            }
        }
        if(Directory.Exists(path))
        {
            string inputs=Path.Combine(path,"RoadTests");
            var files=Directory.GetFiles(Directory.Exists(inputs) ? inputs : path,"*.tsv");
            Array.Sort(files,StringComparer.Ordinal);
            foreach(string file in files)
                Check(Path.GetFileName(file),File.OpenRead(file),new FileInfo(file).Length,files.Length==1);
        }
        else if(string.Equals(Path.GetExtension(path),".zip",StringComparison.OrdinalIgnoreCase))
        {
            using var zip=ZipFile.OpenRead(path);
            foreach(var item in zip.Entries)
            {
                if(item.FullName=="RoadTests/"+item.Name && item.Name.EndsWith(".tsv",StringComparison.Ordinal))
                    Check(item.Name,item.Open(),item.Length,item.Name.StartsWith("Player-",StringComparison.Ordinal));
            }
        }
        else Check(Path.GetFileName(path),File.OpenRead(path),new FileInfo(path).Length,true);
        if(total==0) throw new InvalidDataException("No road traces in report");
        Console.WriteLine($"Replayed {total-failed}/{total} matching traces");
        return failed==0 ? 0 : 1;
    }

    public static int Run(string[] args)
    {
        if(args.Length==2 && args[0]=="--road-replay") return Replay(args[1]);
        int seed=RoadPlaytests.NewSeed(),first=1,countCases=RoadPlaytests.BatchSize;
        string output=null;
        for(int i=1;i<args.Length;i+=2)
        {
            if(i+1==args.Length) return Usage();
            if(args[i]=="--output") { output=args[i+1]; continue; }
            if(!int.TryParse(args[i+1],NumberStyles.None,CultureInfo.InvariantCulture,out int n)) return Usage();
            switch(args[i])
            {
                case "--seed": seed=n; break;
                case "--cases" when n>=1 && n<=10000: countCases=n; break;
                case "--case" when n>=1 && n<=10000: first=n; break;
                default: return Usage();
            }
        }
        if(args[0]!="--road-tests") return Usage();
        if(Array.IndexOf(args,"--case")>=0)
        {
            if(Array.IndexOf(args,"--cases")>=0) return Usage();
            countCases=1;
        }
        Console.WriteLine($"Road tests seed {seed}, first {first}, cases {countCases}");
        var suite=new RoadPlaytests(seed,Survey);
        if(output!=null) Directory.CreateDirectory(output);
        int failed=0,builds=0,rejected=0;
        RoadTestSheet sheet=null;
        for(int i=first;i<first+countCases;i++)
        {
            try
            {
                if(output!=null && (i-first)%RoadPlaytests.BatchSize==0) sheet=new RoadTestSheet(seed);
                suite.Run(i,sheet);
                builds+=suite.Builds;
                rejected+=suite.Rejections;
                Console.WriteLine($"PASS {i} {suite.Name} · {suite.Result}");
            }
            catch(Exception e)
            {
                failed++;
                Console.Error.WriteLine($"FAIL {i} {suite.Name} · --road-tests --seed {seed} --case {i}\n{e}");
            }
            if(output!=null && suite.Trace!=null)
            {
                using var file=new FileStream(Path.Combine(output,$"{seed}-{i}-{suite.Name}.tsv"),FileMode.CreateNew);
                using var writer=new StreamWriter(file);
                suite.Trace.Write(writer);
            }
            if(sheet!=null && (i==first+countCases-1 || (i-first+1)%RoadPlaytests.BatchSize==0))
            {
                using var file=new FileStream(Path.Combine(output,$"{seed}-through-{i}.svg"),FileMode.CreateNew);
                using var writer=new StreamWriter(file);
                writer.Write(sheet.Svg());
            }
        }
        Console.WriteLine($"Seed {seed}: {countCases-failed}/{countCases} passed, {builds} built, {rejected} rejected in passing cases");
        return failed==0?0:1;
    }

    static int Usage()
    {
        Console.Error.WriteLine("--road-tests [--seed N] [--cases N | --case N] [--output folder] or --road-replay <file.tsv | directory | Share.zip>");
        return 2;
    }
}
