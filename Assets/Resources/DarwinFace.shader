Shader "Darwin/LivingFace"
{
    Properties
    {
        _Gaze ("Iris direction / independent movement / alertness", Vector) = (0,0,0,0)
        _Blink ("Eyelid opening", Float) = 1
        _Gulp ("Swallow", Float) = 0
        _Phase ("Individual", Float) = 0
        _Color ("Membrane lid", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            UNITY_INSTANCING_BUFFER_START(Face)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Gaze)
                UNITY_DEFINE_INSTANCED_PROP(float, _Blink)
                UNITY_DEFINE_INSTANCED_PROP(float, _Gulp)
                UNITY_DEFINE_INSTANCED_PROP(float, _Phase)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Face)
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 part : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; half3 color : TEXCOORD0; float3 normal : TEXCOORD1; float3 world : TEXCOORD2; float2 lid : TEXCOORD3; };
            V vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float4 gaze = UNITY_ACCESS_INSTANCED_PROP(Face, _Gaze);
                float blink = UNITY_ACCESS_INSTANCED_PROP(Face, _Blink);
                float gulp = UNITY_ACCESS_INSTANCED_PROP(Face, _Gulp);
                float phase = UNITY_ACCESS_INSTANCED_PROP(Face, _Phase);
                float type = v.part.x, side = v.part.y;
                float opening = max(.045, blink + side * sin(phase) * (1-blink) * .065);
                float3 p;
                half3 color;
                float3 center = float3(side*.30,.435,.235);
                float alert=saturate(gaze.w), curious=sin(_Time.y*1.5+phase)*.025;
                float tilt=-side*(.10+alert*.42+curious);
                {
                    float2 iris = gaze.xy + float2(side*gaze.z, sin(_Time.y*1.9+phase+side)*.0025);
                    if (type < .5)
                    {
                        p = center + v.pos.xyz * float3(.40*(1+gulp*.08),.26,.43);
                        color = half3(.78,.97,.94);
                        half key = saturate(dot(v.normal, normalize(float3(-.55,.85,-.3))));
                        color *= .65 + key*.35;
                        half shine = saturate(v.normal.y); shine *= shine; shine *= shine;
                        color += shine*.08;
                    }
                    else
                    {
                        float height = .13 * sqrt(saturate(1-dot(iris/float2(.20,.22),iris/float2(.20,.22))));
                        float3 irisCenter = center + float3(iris.x,height+.004,iris.y+.02);
                        if (type < 1.5)
                        {
                            float alert = saturate(gaze.w);
                            p = irisCenter + v.pos.xyz*float3(.225-alert*.025,.055,.26-alert*.025);
                            color = half3(.015,.018,.036);
                        }
                        else if (type < 2.5)
                        {
                            p = irisCenter + float3(-.038,.033,.035) + v.pos.xyz*float3(.068,.022,.072);
                            color = half3(.96,1,1);
                        }
                        else
                        {
                            p=center+float3(0,.016,0)+v.pos.xyz*float3(.425,.39,.455);
                            color=UNITY_ACCESS_INSTANCED_PROP(Face,_Color).rgb*.66;
                        }
                    }
                    p.z = center.z + (p.z-center.z) * opening * (1-gulp*.17);
                    p.z += (p.x-center.x)*tilt;
                }
                V o; o.world=TransformObjectToWorld(p); o.pos = TransformWorldToHClip(o.world); o.color = color;
                o.normal=TransformObjectToWorldNormal(v.normal);
                // Local -Z points toward the tail. Clip before blink and eye tilt.
                o.lid=float2(type,-v.pos.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                // Only the upper cap is an eyelid; the rest exposes the large iris.
                if(i.lid.x>2.5) clip(i.lid.y-.115);
                float3 n=normalize(i.normal), v=SafeNormalize(GetCameraPositionWS()-i.world);
                float shine=pow(saturate(dot(n,normalize(v+float3(-.45,.8,.35)))),65)*.3;
                return half4(i.color+shine,1);
            }
            ENDHLSL
        }
    }
}
