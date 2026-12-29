using System;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public enum Arrival { Intro, Island, Approach, Region, Return, Cover, Loading, Reveal, Playing }

    // A single clock for the map, marker and sheet. Independent of simulation time.
    public sealed class WelcomeJourney
    {
        public Arrival Step { get; private set; } = Arrival.Intro;
        public CityMap Selected { get; private set; }
        public float Progress { get; private set; }
        public bool Reduced { get; private set; }
        public bool Moving => Duration>0;
        public bool CanReturn => Step==Arrival.Approach || Step==Arrival.Region;
        public float Detail => Step==Arrival.Approach ? Ease((Progress-.68f)/.32f) :
            Step==Arrival.Region || Step==Arrival.Cover || Step==Arrival.Loading ? 1 : 0;
        public float Curtain => Step==Arrival.Cover ? Progress : Step==Arrival.Loading ? 1 :
            Step==Arrival.Reveal ? 1-Progress : 0;

        float Duration => Step switch
        {
            Arrival.Intro=>2.25f, Arrival.Approach=>1.1f, Arrival.Return=>.78f,
            Arrival.Cover=>.28f, Arrival.Reveal=>.48f, _=>0
        };

        // The island and a focused region each define a complete affine transform.
        // Interpolating transforms keeps the selected point on a straight path, even
        // if the viewport changes or the player backs out while zooming.
        V from, to;
        float startZoom;
        float Blend => Ease(Progress);
        public float Focus => Step switch
        {
            Arrival.Approach=>startZoom+(1-startZoom)*Blend,
            Arrival.Return=>startZoom*(1-Blend),
            Arrival.Region or Arrival.Cover or Arrival.Loading or Arrival.Reveal=>1,
            _=>0
        };
        V Target => Step==Arrival.Approach ? V.Lerp(from,to,Blend) : to;

        public static float Ease(float t)
        {
            float remaining=1-Math.Clamp(t,0,1);
            return 1-remaining*remaining*remaining;
        }

        void Begin(Arrival step)
        {
            Step=step;
            Progress=0;
            if(Reduced && Moving) Advance(Duration);
        }

        public void ReduceMotion(bool value)
        {
            Reduced=value;
            if(value && Moving) Advance(Duration);
        }

        public void Skip()
        {
            if(Step==Arrival.Intro) Begin(Arrival.Island);
        }

        public void Choose(CityMap id,RegionProfile region)
        {
            if(Step!=Arrival.Island && Step!=Arrival.Region) return;
            if(Step==Arrival.Region && id==Selected) return;
            Selected=id;
            startZoom=Focus;
            from=startZoom==0 ? AtlasPoint(region) : to;
            to=AtlasPoint(region);
            Begin(Arrival.Approach);
        }

        public void Back()
        {
            if(!CanReturn) return;
            startZoom=Focus;
            to=Target;
            Begin(Arrival.Return);
        }

        public void Start()
        {
            if(Step==Arrival.Region) Begin(Arrival.Cover);
        }

        // Only the host can advance past Loading, after mounting the chosen world.
        public void Mounted(bool success)
        {
            if(Step==Arrival.Loading) Begin(success ? Arrival.Reveal : Arrival.Region);
        }

        public void Advance(float seconds)
        {
            if(!Moving || seconds<=0) return;
            Progress=Math.Min(1,Progress+seconds/Duration);
            if(Progress<1) return;
            switch(Step)
            {
                case Arrival.Intro: case Arrival.Return: Begin(Arrival.Island); break;
                case Arrival.Approach: Begin(Arrival.Region); break;
                case Arrival.Cover: Begin(Arrival.Loading); break;
                case Arrival.Reveal: Begin(Arrival.Playing); break;
            }
        }

        // TWD97 / TM2 121, north up. Outer pixel edges of TaiwanRelief.
        public static V AtlasPoint(RegionProfile p) =>
            new V((p.East-136070)/230400f,(2815470-p.North)/409600f);

        public const float CardWidth=432;
        public const float PinWidth=208;
        public const float PinHeight=60;
        public static V LabelCenter(CityMap id,float width,float height)
        {
            float x=width*.51f;
            return id switch
            {
                CityMap.Touqian=>new V(x-248,height*.225f),
                CityMap.Tamsui=>new V(x+320,height*.295f),
                CityMap.Keelung=>new V(x+320,height*.155f),
                _=>throw new ArgumentOutOfRangeException(nameof(id))
            };
        }

        public (V origin,V size) Frame(float width,float height)
        {
            float h=Math.Min(height*.94f,width*.72f);
            var size=new V(h*9/16,h);
            var overview=new V(width*.51f,height*.5f)-size*.5f;
            var destination=new V((width-CardWidth-48)*.5f,height*.5f);
            const float zoom=6;
            return (V.Lerp(overview,destination-size*zoom*Target,Focus),size*(1+(zoom-1)*Focus));
        }
    }
}
