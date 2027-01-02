using System;

namespace FormosaMeridian.Foundation
{
    // Camera time, independent of traffic ticks. A dead band keeps a stationary
    // camera from restarting the fade. Only two adjacent levels overlap.
    public struct DetailTransition
    {
        public const float Seconds=.30f;
        bool initialized;
        int target;
        float position;

        // A negative delta requests a deterministic still (review or reduced motion).
        public float Vehicle(float squaredDistance,float delta)
        {
            int level=initialized && delta>=0 ? target : 0;
            if(squaredDistance<90*90) level=0;
            else if(squaredDistance>=170*170) level=2;
            else if((level==0 && squaredDistance>=105*105) ||
                    (level==2 && squaredDistance<145*145)) level=1;
            return Advance(level,delta);
        }

        public float Tree(float squaredDistance,float delta)
        {
            int level=initialized && delta>=0 ? target : (squaredDistance>=185*185 ? 1 : 0);
            if(squaredDistance<175*175) level=0;
            if(squaredDistance>=195*195) level=1;
            return Advance(level,delta);
        }

        float Advance(int level,float delta)
        {
            target=level;
            if(!initialized || delta<0)
            {
                initialized=true;
                return position=level;
            }
            float step=Math.Min(delta,.1f)/Seconds;
            position+=Math.Clamp(level-position,-step,step);
            int from=(int)position;
            float t=position-from;
            return from+t*t*(3-2*t);
        }
    }
}
