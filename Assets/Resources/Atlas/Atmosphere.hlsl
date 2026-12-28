#ifndef FORMOSA_MERIDIAN_ATMOSPHERE
#define FORMOSA_MERIDIAN_ATMOSPHERE
// Display-space palette shared by the district, traffic and terrain passes.
float4 _AtlasSun; // xyz toward sun, w daylight fraction
float4 _AtlasTwilight; // rgb horizon shared with camera, w golden light
TEXTURE2D(_AtlasShade);
SAMPLER(sampler_AtlasShade);
TEXTURE2D(_AtlasDetail);
SAMPLER(sampler_AtlasDetail);

float3 Detail(float2 uv)
{
    return SAMPLE_TEXTURE2D(_AtlasDetail,sampler_AtlasDetail,uv/256.).rgb-.5;
}

float ShadeAt(float2 p)
{
    float shade=SAMPLE_TEXTURE2D(_AtlasShade,sampler_AtlasShade,p/3072.+.5).r;
    return shade*(1.-smoothstep(1510.,1536.,max(abs(p.x),abs(p.y))));
}

float3 SunTint()
{
    float warm=1.-smoothstep(.34,.72,_AtlasSun.y);
    float3 sun=lerp(float3(1.,1.,1.),float3(1.08,.93,.81),warm);
    return sun+float3(.235,.175,-.10)*_AtlasTwilight.w;
}

float3 DayTint()
{
    return lerp(float3(.39,.51,.67),SunTint(),_AtlasSun.w);
}

float3 Sunlight(float3 normal, float shade)
{
    float diffuse=saturate(dot(normal,_AtlasSun.xyz));
    float3 direct=SunTint()*(.64+.41*diffuse);
    direct*=1.-float3(.41,.37,.29)*shade;
    return lerp(float3(.39,.51,.67),direct,_AtlasSun.w);
}

float3 Upward(float2 xz)
{
    return float3(xz.x,sqrt(saturate(1.-dot(xz,xz))),xz.y);
}

float4 _AtlasSeason;

// Keep the local soil and moisture variation through the calendar. Dry patches
// turn straw-coloured first. Sheltered grass stays greener in a mild winter.
float3 Grass(float3 rgb,float patchMoisture)
{
    float luma=dot(rgb,float3(.25,.65,.10));
    float wet=saturate(.34+patchMoisture*.78+(rgb.g-rgb.r)*.95);
    float3 spring=lerp(rgb,luma*float3(1.04,1.22,.65),.65);
    float3 summer=rgb*float3(.61,.98,.96);
    // Counter the blue ambient light on dry seed heads after sunset.
    float night=1.-_AtlasSun.w;
    float3 autumn=lerp(rgb,luma*float3(1.43+.27*night,1.04,.49),.95-.58*wet);
    float3 winter=lerp(rgb,luma*float3(1.23+.17*night,1.15,1.06),.96-.23*wet)*.93;
    return winter*_AtlasSeason.x+spring*_AtlasSeason.y+summer*_AtlasSeason.z+autumn*_AtlasSeason.w;
}
float3 Leaves(float3 rgb,float3 p,float2 radial,float evergreen)
{
    // Blend three projections to keep leaf clusters round on steep faces.
    float3 n=Upward(radial);
    float3 w=n*n;
    float3 clump=Detail(p.xz*1.9)*w.y+Detail(p.xy*1.9)*w.z+Detail(p.zy*1.9)*w.x;
    // Use all three axes for the smaller leaves too, avoiding stretched streaks.
    float3 leaf=Detail(p.xz*7.+clump.xy)*w.y+Detail(p.xy*7.+clump.yz)*w.z+Detail(p.zy*7.+clump.zx)*w.x;
    float sun=saturate(dot(n,_AtlasSun.xyz));
    float luma=dot(rgb,float3(.25,.65,.10));
    // Preserve the seeded differences between crowns through every season.
    float gold=saturate((rgb.r/max(.03,rgb.g)-.49)*2.15);
    float3 spring=lerp(rgb,float3(.94,1.14,.69)*luma,.32);
    float3 summer=rgb*float3(.72,.91,1.08);
    float3 autumn=luma*lerp(float3(1.65,.52,.29),float3(1.69,1.12,.31),gold);
    float3 winter=lerp(rgb,float3(1.05,.97,.83)*luma,.78)*.86;
    float3 foliage=winter*_AtlasSeason.x+spring*_AtlasSeason.y+summer*_AtlasSeason.z+autumn*_AtlasSeason.w;
    rgb=lerp(foliage,rgb*float3(.84,.98,1.04),evergreen*.91);
    rgb*=1.+.32*clump.x+.42*leaf.y+.15*clump.z;
    rgb+=float3(.088,.094,.032)*max(0.,clump.y+leaf.z);
    float3 lit=rgb*DayTint()*lerp(.92,.66+.56*sun,_AtlasSun.w);
    return lit+float3(.072,.054,.009)*sun*sun*_AtlasTwilight.w;
}

float3 AerialPerspective(float3 rgb, float dist)
{
    float air = 1.0-exp2(-max(0.,dist-120.)*.00042);
    float3 haze=lerp(float3(.31,.47,.54)*DayTint(),_AtlasTwilight.rgb,.44*_AtlasTwilight.w);
    float3 sky = lerp(haze,_AtlasTwilight.rgb,smoothstep(1650.,4700.,dist));
    return lerp(rgb,sky,max(air,smoothstep(3400.,5100.,dist)));
}
#endif
