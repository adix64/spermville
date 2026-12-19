using UnityEngine;
using BatGizmo;
using System.Collections.Generic;

sealed class GlassReef : MonoBehaviour
{
    Material paint;
    readonly List<Mesh> custom=new List<Mesh>();
    readonly Transform[] reef=new Transform[9], seeds=new Transform[5], fins=new Transform[2];
    readonly Vector3[] bases=new Vector3[9];
    readonly Color aqua=new Color(.14f,1.35f,1.45f,.68f), yellow=new Color(1.75f,.91f,.18f,.95f),
        plum=new Color(.67f,.18f,.95f,.61f), lime=new Color(.32f,1.25f,.6f,.68f);
    Transform bell, guardian;
    Vector3 origin, anchor;
    int caught, visit, cycle;
    float age, reset, glow, unit, beat;
    public int Caught => caught;
    public bool Protected => glow>0;
    Mesh Finish(ReefMesh b,string label){var m=b.Finish(label);custom.Add(m);return m;}
    Transform Show(Mesh m)
    {
        var t=new GameObject(m.name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
        t.SetParent(transform,false);
        t.GetComponent<MeshFilter>().sharedMesh=m;
        var r=t.GetComponent<MeshRenderer>();r.sharedMaterial=paint;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        return t;
    }
    public void Build()
    {
        paint=new Material(Resources.Load<Shader>("Reef"));
        var polyp=new ReefMesh();
        for(int i=0;i<8;i++)
        {
            var n=Quaternion.Euler(0,45*i,0)*Vector3.right;
            var stem=n*.6f;
            var end=stem*1.72f+Vector3.up*(.45f+.24f*(i%3));
            polyp.Beam(stem*.18f,end,.27f,.034f,new Color(.019f,.23f,.27f,.34f),5);
            polyp.Oval(end,new Vector3(.135f,.16f,.135f),new Color(.14f,.62f,.52f,.42f),6,4);
        }
        var reefMesh=Finish(polyp,"Glass polyps");
        for(int i=0;i<reef.Length;i++)reef[i]=Show(reefMesh);
        var jelly=new ReefMesh();
        for(int i=0;i<12;i++)
        {
            var n=Quaternion.Euler(0,30*i,0)*Vector3.right;
            var a=n*.75f-Vector3.up*.053f;
            var b=a*1.16f-Vector3.up*.62f;
            var c=a*.9f-Vector3.up*(1.53f+.38f*(i%4));
            jelly.Beam(a,b,.076f,.052f,plum,5);
            jelly.Beam(b,c,.053f,.013f,aqua,5);
            jelly.Oval(c,Vector3.one*.079f,aqua,6,4);
            jelly.Oval(a,new Vector3(.246f,.24f,.235f),i%3==0?aqua:plum,8,4);
            jelly.Beam(n*.08f+Vector3.up*.71f,a,.018f,.041f,aqua,4);
        }
        jelly.Oval(Vector3.up*.16f,new Vector3(1,.69f,1),new Color(.18f,.32f,.89f,.45f),20,10);
        jelly.Oval(Vector3.up*.37f,Vector3.one*.38f,new Color(.97f,.4f,.78f,.63f));
        bell=Show(Finish(jelly,"Glass bell"));
        var spore=new ReefMesh();
        spore.Oval(Vector3.zero,Vector3.one*.164f,yellow,9,6);
        for(int i=0;i<5;i++)
        {
            var n=Quaternion.Euler(0,72*i,0)*Vector3.right;
            spore.Beam(n*.108f,n*.34f,.102f,.011f,new Color(1.45f,.46f,.15f,.84f),5);
        }
        var star=Finish(spore,"Amber spark");
        for(int i=0;i<5;i++)seeds[i]=Show(star);
        var wing=new ReefMesh();
        for(int i=0;i<4;i++)
        {
            var tip=new Vector3(.98f-i*.145f,.04f,-.2f-.26f*i);
            wing.Beam(Vector3.zero,tip,.16f,.024f,i%2==0?lime:aqua,7);
            wing.Oval(tip,Vector3.one*.052f,yellow,7,5);
        }
        var fan=Finish(wing,"Silk fins");
        for(int i=0;i<2;i++)fins[i]=Show(fan);
        var veil=new ReefMesh();veil.Oval(Vector3.zero,new Vector3(1,.92f,1),new Color(.16f,.93f,.77f,.15f),22,12);
        guardian=Show(Finish(veil,"Pulse membrane"));
    }
    public void Begin(Vector3 p,int gen,int seed,float scale)
    {
        gameObject.SetActive(true);
        origin=p;age=reset=glow=beat=0;visit=gen;unit=scale;cycle=0;
        for(int i=0;i<reef.Length;i++)
        {
            bases[i]=new Vector3((i%3-1)*7.4f+Mathf.Sin(seed%523+i*3.86f)*2.7f,0,(i/3-1)*10.7f+Mathf.Cos(i*4.86f+gen)*3.2f);
            reef[i].rotation=Quaternion.Euler(0,i*27+gen*61,0);
        }
        Offer(p);
        guardian.gameObject.SetActive(false);
        foreach(var f in fins)f.gameObject.SetActive(gen>1);
    }
    void Offer(Vector3 p)
    {
        var side=((BGRun.Index+visit+cycle)&1)==0?1:-1;
        anchor=p+new Vector3(side*1.48f,0,cycle%2==0?3.11f:-3.24f)*unit;
        caught=0;reset=0;beat=0;cycle++;
        foreach(var seed in seeds)seed.gameObject.SetActive(true);
    }
    public bool Step(Transform player,float size,float dt,bool collect)
    {
        var p=player.position;
        age+=dt;beat+=dt;glow=Mathf.Max(0,glow-dt);
        paint.SetFloat("_Clock",age);
        for(int i=0;i<reef.Length;i++)
        {
            var d=bases[i]-(p-origin)*.9f/unit;
            d.x=Mathf.Repeat(d.x+11.1f,22.2f)-11.1f;
            d.z=Mathf.Repeat(d.z+16,32)-16;
            reef[i].position=p+unit*d+Vector3.down*2.75f;
            float radius=(.87f+.22f*(i%4)+.09f*Mathf.Sin(age*2+i))*unit;
            reef[i].localScale=new Vector3(radius,1,radius);
        }
        if(reset>0)
        {
            reset=Mathf.Max(0,reset-dt);
            if(reset==0)Offer(p);
        }
        else if((anchor-p).sqrMagnitude>unit*unit*151)Offer(p);
        float pulse=Mathf.Sin(age*3.4f);
        var centre=anchor+new Vector3(Mathf.Sin(beat*.8f)*.38f,0,Mathf.Sin(beat*.4f)*.24f)*unit;
        float fade=reset<=0?1:Mathf.Clamp01((reset-9)*.8f);
        bell.position=centre+Vector3.down*1.63f;
        bell.rotation=Quaternion.Euler(39,age*18,16);
        float w=1.1f+.14f*pulse;
        bell.localScale=Vector3.Scale(new Vector3(w,1-.16f*pulse,w),new Vector3(unit,1,unit))*fade;
        bool reward=false;
        for(int i=0;i<seeds.Length;i++)
        {
            var s=seeds[i];if(!s.gameObject.activeSelf)continue;
            s.position=centre+Quaternion.Euler(0,72*i+beat*20,0)*Vector3.forward*(1.66f*unit);
            s.localScale=Vector3.one*(unit*(1+.14f*Mathf.Sin(i+age*6)));
            s.rotation=Quaternion.Euler(0,age*48,0);
            if(collect && Vector3.Distance(p,s.position)<.56f*size+.23f*unit)
            {
                s.gameObject.SetActive(false);caught++;
                BGAudio.Synth("gem",.58f,1+caught*.18f);BGHaptics.Light();
                if(caught>=3)
                {
                    foreach(var seed in seeds)seed.gameObject.SetActive(false);
                    reset=10.4f;glow=5;reward=true;break;
                }
            }
        }
        guardian.gameObject.SetActive(glow>0);
        guardian.position=p;guardian.localScale=Vector3.one*(size*(1.02f+.054f*pulse));
        for(int i=0;i<2;i++)
        {
            var f=fins[i];int side=i==0?-1:1;
            f.gameObject.SetActive(visit>1 || glow>0);
            f.position=p+player.rotation*new Vector3(.32f*side,-.11f,-.16f)*size;
            f.rotation=player.rotation*Quaternion.Euler(0,0,side*Mathf.Sin(age*10)*26);
            float a=size*(glow>0?.96f:.54f+.065f*Mathf.Min(visit,5));
            f.localScale=new Vector3(a*side,a,a);
        }
        return reward;
    }
    public void Retract()
    {
        guardian.gameObject.SetActive(false);
        foreach(var f in fins)f.gameObject.SetActive(false);
        glow=0;
    }
    void OnDestroy(){foreach(var m in custom)Destroy(m);Destroy(paint);}
}