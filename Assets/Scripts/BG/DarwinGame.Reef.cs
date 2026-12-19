using UnityEngine;
using BatGizmo;

public partial class DarwinGame
{
    GlassReef reef;
    Quaternion above;
    Vector3 entry;
    float revealTime, tide;
    bool revealing, nextGeneration;
    B subject;

    void BeginReef()
    {
        if(!reef)
        {
            above=cam.transform.rotation;
            var t=new GameObject("Drift reef").transform;t.SetParent(transform,false);
            reef=t.gameObject.AddComponent<GlassReef>();reef.Build();
        }
        reef.Begin(player.t.position,gen,worldSeed,Mathf.Pow(player.size,.72f));
        tide=0;
    }
    void CloseReef()
    {
        if(!reef)return;
        if(revealing)ReturnAbove();
        reef.gameObject.SetActive(false);
        cam.transform.rotation=above;
    }
    void TickReef(float dt)
    {
        if(!reef || !reef.gameObject.activeSelf || !player.alive || dt<=0)return;
        tide=Mathf.Max(0,tide-dt);
        if(!reef.Step(player.t,player.size,dt,!LearningFirstGeneration && !SettlingEvolution))return;
        graceT=Mathf.Max(5,graceT);
        Hatch();
        BGRun.Score+=25;
        BGAudio.Synth("unlock",.68f);BGHaptics.Success();
        player.visual.Swallow(.72f);tide=1;
    }
    bool Dive(bool adapt)
    {
        if(!reef || !reef.gameObject.activeSelf || seededEcology!=null || BGSettings.ReducedMotion)return false;
        revealing=true;nextGeneration=adapt;revealTime=0;
        entry=cam.transform.position;
        subject=player.swallowedBy??player;
        movementPointer.Clear();fingerCamera.SetPointer(false,Vector2.zero);
        fingerCamera.enabled=false;
        return true;
    }
    void ReturnAbove()
    {
        revealing=false;
        cam.transform.rotation=above;
        fingerCamera.enabled=true;
        ResetPlayerCamera();
        cam.transform.position=player.t.position+fingerCamera.BaseOffset;
        if(microcosm)microcosm.Tick(0);
    }
    void SwimPast(float dt)
    {
        if(BGShell.I.Current!=BGShell.State.Playing || BGShell.I.AnyModal || dt<=0)return;
        revealTime+=dt;
        float t=Mathf.Clamp01(revealTime/1.76f);
        if(player.swallowedBy!=null)
        {
            subject.t.localScale=Vector3.Lerp(subject.t.localScale,Vector3.one*subject.size,1-Mathf.Exp(-dt*6));
            subject.visual.State(Vector3.zero,subject.size,RelativeColor(subject.size/player.size),1f);
            UpdateSwallow(player,Mathf.Min(.075f,dt*.81f));
        }
        if(nextGeneration)reef.Step(player.t,player.size,dt,false);
        float mix=Mathf.SmoothStep(0,1,t*2.9f);
        if(nextGeneration)mix*=Mathf.SmoothStep(0,1,(1-t)*4);
        Vector3 focus=subject.t.position-subject.t.forward*(.3f*subject.size);
        var path=(Vector3.up*3.1f+Vector3.right*Mathf.Lerp(-1.3f,1.3f,t)+Vector3.back*.64f)*subject.size;
        var point=Vector3.Lerp(entry,focus+path,mix);
        cam.transform.SetPositionAndRotation(point,Quaternion.Slerp(above,Quaternion.LookRotation(focus-point,Vector3.forward),mix));
        if(microcosm)microcosm.Tick(dt);
        if(t<1 || player.swallowedBy!=null)return;
        ReturnAbove();
        if(nextGeneration)AdvanceGeneration();else FinishDeath();
    }
}