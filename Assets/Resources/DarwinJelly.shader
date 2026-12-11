Shader "Darwin/JellyMembrane"
{
    Properties
    {
        _Color ("Species", Color) = (.35,.95,.6,1)
        _MatCap ("Glossy studio lighting", 2D) = "white" {}
        _SatinCap ("Soft studio lighting", 2D) = "white" {}
        _PlayerPearl ("Permanent white player", Float) = 0
        _Speed ("Swim", Float) = 0
        _Gulp ("Swallow", Float) = 0
        _Phase ("Cell seed", Float) = 0
        _SwimPhase ("Continuous swim phase", Float) = 0
        _Tail1 ("Recent trailing membrane", Vector) = (0,0,-.8,0)
        _Tail2 ("Older trailing membrane", Vector) = (0,0,-1.6,0)
        _Tail3 ("Flagellum tip", Vector) = (0,0,-2.4,0)
        _Contact ("Contact direction and pressure", Vector) = (0,0,1,0)
        _Engulf ("Absorption center and radius", Vector) = (0,0,1,0)
        _Envelop ("Membrane enclosure", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MatCap); SAMPLER(sampler_MatCap);
            TEXTURE2D(_SatinCap); SAMPLER(sampler_SatinCap);
            float _PlayerPearl;
            UNITY_INSTANCING_BUFFER_START(Jelly)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
                UNITY_DEFINE_INSTANCED_PROP(float, _Speed)
                UNITY_DEFINE_INSTANCED_PROP(float, _Gulp)
                UNITY_DEFINE_INSTANCED_PROP(float, _Phase)
                UNITY_DEFINE_INSTANCED_PROP(float, _SwimPhase)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tail1)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tail2)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tail3)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Contact)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Engulf)
                UNITY_DEFINE_INSTANCED_PROP(float, _Envelop)
            UNITY_INSTANCING_BUFFER_END(Jelly)
            struct A { float4 pos : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; float3 local : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o; UNITY_TRANSFER_INSTANCE_ID(v,o);
                float3 p=v.pos.xyz;
                float phase=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Phase);
                float speed=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Speed);
                float gulp=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Gulp);
                float t=_Time.y*3.1+phase;
                float swim=UNITY_ACCESS_INSTANCED_PROP(Jelly,_SwimPhase);
                float3 normal=v.normal;
                // The authored drop already has continuous positions and profile normals.
                // Bend its entire rear through one smooth curve, preserving the shoulder's
                // position, tangent and radius. No separate tail material or surface.
                float q=saturate(-p.z/2.3), w=1-q;
                if(q>0)
                {
                    float3 a=float3(0,0,0), b=float3(0,0,-2.3/3);
                    float3 c=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Tail2).xyz;
                    float3 d=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Tail3).xyz;
                    // Fixed axial stations keep acceleration/history from stretching the tail.
                    c=float3(clamp(c.x,-.42,.42),0,-2.3*2/3);
                    d=float3(clamp(d.x,-.65,.65),0,-2.3);
                    float3 center=3*w*w*q*b+3*w*q*q*c+q*q*q*d;
                    float3 derivative=3*w*w*(b-a)+6*w*q*(c-b)+3*q*q*(d-c);
                    float amplitude=.045+speed*.24;
                    float wave=q*10-swim;
                    center.x+=amplitude*q*q*sin(wave);
                    derivative.x+=amplitude*(2*q*sin(wave)+10*q*q*cos(wave));
                    float3 tangent=SafeNormalize(derivative);
                    float3 side=SafeNormalize(float3(-tangent.z,0,tangent.x));
                    p=center+side*p.x+float3(0,p.y,0);
                    normal=SafeNormalize(side*v.normal.x+float3(0,v.normal.y,0)-tangent*v.normal.z*2.3/max(.01,length(derivative)));
                }
                float ripple=sin(v.pos.x*7+t)*sin(v.pos.z*6-t*.7)*(.009+speed*.006)*(1-q)*(1-q);
                p+=normal*(ripple+sin(v.pos.z*9-t*2)*gulp*.018*(1-q));
                float4 contact=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Contact);
                float facing=saturate(dot(normal,contact.xyz));
                p-=contact.xyz*facing*facing*contact.w*.085*(1-q);
                float4 engulf=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Engulf);
                float envelop=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Envelop);
                float3 ray=SafeNormalize(p);
                float projection=dot(ray,engulf.xyz);
                float perpendicular=max(0,dot(engulf.xyz,engulf.xyz)-projection*projection);
                float radius=engulf.w+.07;
                float lobe=saturate(1-perpendicular/max(.001,radius*radius*1.6))*step(0,projection);
                float reach=projection+sqrt(max(0,radius*radius-perpendicular));
                float extension=max(0,reach-length(p))*lobe*envelop;
                p+=ray*extension;
                normal=SafeNormalize(lerp(normal,SafeNormalize(p-engulf.xyz),saturate(extension*2)));
                o.world=TransformObjectToWorld(p); o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal); o.local=v.pos.xyz; return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 species=UNITY_ACCESS_INSTANCED_PROP(Jelly,_Color).rgb;
                species=lerp(species,half3(1,1,1),_PlayerPearl);
                float3 n=normalize(i.normal);
                float3 view=SafeNormalize(GetCameraPositionWS()-i.world);
                // The original Fists of Rubbah ceramic/pearl caps, with the same
                // perspective-correct mapping. Deformation and species colours stay independent.
                float3 normalVS=mul((float3x3)UNITY_MATRIX_V,n);
                float3 viewVS=mul((float3x3)UNITY_MATRIX_V,view);
                float3 axisX=normalize(float3(viewVS.z,0,-viewVS.x));
                float3 axisY=cross(viewVS,axisX);
                float2 uv=clamp(float2(dot(normalVS,axisX),dot(normalVS,axisY))*.48+.5,.02,.98);
                half3 glossy=SAMPLE_TEXTURE2D(_MatCap,sampler_MatCap,uv).rgb;
                half3 satin=SAMPLE_TEXTURE2D(_SatinCap,sampler_SatinCap,uv).rgb;
                half shade=dot(lerp(satin,glossy,.78),half3(.2126,.7152,.0722));
                half spec=max(0,dot(glossy,half3(.2126,.7152,.0722))-.23)*.78*1.65;
                half3 base=species*(.30+shade*1.65)+spec*half3(.92,.97,1);
                // The player's permanent white species remains white under the cap lighting.
                if (_PlayerPearl>.5)
                {
                    half luminance=dot(base,half3(.2126,.7152,.0722));
                    base=lerp(luminance.xxx,base,.10);
                }
                return half4(base,1);
            }
            ENDHLSL
        }
    }
}
