using System;
using System.Numerics;

namespace FormosaMeridian.Foundation
{
    public static class FoliageCalendar
    {
        public static readonly DateTime Epoch=new DateTime(2026,4,1);
        static readonly Vector4[] Seasons={Vector4.UnitX,Vector4.UnitY,Vector4.UnitZ,Vector4.UnitW};

        // One calendar month either side of each change, with a full month
        // at peak colour. Date arithmetic keeps leap days in sync with the HUD.
        public static Vector4 Weights(double seconds,int preview=-1)
        {
            if(preview>=0) return Seasons[preview];
            double days=(seconds+Daylight.StartMinute)/1440;
            var date=Epoch.AddDays(Math.Floor(days));
            int season=date.Month%12/3;
            if(date.Month%3==1) return Seasons[season];
            float t=(float)((date.Day-1+days-Math.Floor(days))/DateTime.DaysInMonth(date.Year,date.Month));
            if(date.Month%3==0) { season=(season+3)%4; t+=1; }
            t*=.5f;
            return Vector4.Lerp(Seasons[season],Seasons[(season+1)%4],t*t*(3-2*t));
        }
    }

    // The HUD advances one minute per simulated second. Keep the presentation
    // clock continuous between ticks, including the wrap from midnight to 00:01.
    public readonly struct Daylight
    {
        public const int StartMinute = 480;
        public readonly Vector3 Direction;
        public readonly float Strength;
        public readonly float Glow;
        public readonly Vector3 Horizon;

        static float Smooth(float value)
        {
            float t=Math.Clamp(value,0,1);
            return t*t*(3-2*t);
        }

        public Daylight(double seconds)
        {
            double hour = (seconds % 1440 + StartMinute - 720) * (Math.PI / 720);
            float altitude = (float)Math.Cos(hour);
            // East is +X. Cap the projection at grazing angles and fade to
            // diffuse moonlight instead of casting horizon-length silhouettes.
            Direction = Vector3.Normalize(new Vector3(-(float)Math.Sin(hour),
                Math.Max(.44f,altitude),-.37f));
            Strength = Smooth((altitude+.16f)/.58f);

            // Use the true altitude, before the shadow projection cap.
            // Peak roughly 35 minutes after sunrise and before sunset.
            Glow = Smooth((altitude+.16f)/.31f)*Smooth((.5f-altitude)/.35f);
            var sky=Vector3.Lerp(new Vector3(.165f,.243f,.337f),new Vector3(.76f,.85f,.87f),Strength);
            var gold=new Vector3(1f,.80f,.36f+.24f*Strength);
            Horizon=Vector3.Lerp(sky,gold,Glow*.9f);
        }
    }
}
