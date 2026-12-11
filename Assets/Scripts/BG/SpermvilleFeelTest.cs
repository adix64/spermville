// Focused runtime fixture. Both flags are required so normal saves stay isolated.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BatGizmo;
using Unity.Profiling;
using UnityEngine;

public sealed class SpermvilleFeelTest : MonoBehaviour
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    DarwinGame game; object player; IList npcs, foods;
    string output; int failures, errors; readonly List<string> results = new List<string>();
    readonly List<float> frames = new List<float>();
    static object Get(object o, string key) => o.GetType().GetField(key, Fields).GetValue(o);
    static void Set(object o, string key, object v) => o.GetType().GetField(key, Fields).SetValue(o, v);
    object Call(string method, params object[] args) => game.GetType().GetMethod(method, Fields).Invoke(game, args);
    Transform T(object actor) => (Transform)Get(actor, "t");
    DarwinBlobVisual Visual(object actor) => (DarwinBlobVisual)Get(actor, "visual");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (!BG.HasArg("-spermvillefeeltest") || !BG.HasArg("-bgautotest")) return;
        BGAutoTest.Started = true;
        DontDestroyOnLoad(new GameObject("Spermville feel verification", typeof(SpermvilleFeelTest)));
    }
    void Check(string name, bool pass, string detail = "")
    {
        if (!pass) failures++;
        string line = (pass ? "PASS " : "FAIL ") + name + " " + detail;
        results.Add(line); Debug.Log("BG_RESULT spermville_feel " + line);
    }
    void Observe(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
    }
    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(output, name + ".png"));
        yield return null;
    }
    void Place(object actor, Vector3 position, float size)
    {
        Set(actor, "size", size); Set(actor, "alive", true); Set(actor, "swallowedBy", null); Set(actor, "engulfMeal", null);
        Set(actor, "vel", Vector3.zero); T(actor).position = position; T(actor).rotation = Quaternion.identity;
        T(actor).localScale = Vector3.one * size; T(actor).gameObject.SetActive(true); Visual(actor).ResetMotion();
    }
    IEnumerator Start()
    {
        Application.runInBackground = true;
        output = BG.ArgValue("-bgshots", "D:/BatGizmoGames/BatGizmoBuilds/darwinblobs/feel_20261208");
        Directory.CreateDirectory(output); Application.logMessageReceived += Observe;
        while (!BGShell.I || !(BGShell.I.Game is DarwinGame)) yield return null;
        game = (DarwinGame)BGShell.I.Game; player = Get(game, "player"); npcs = (IList)Get(game, "npcs"); foods = (IList)Get(game, "food");
        BGSave.WipeAll(); BGSettings.Load(); BGTutorial.SkipAll = true;
        if (BG.HasArg("-spermvillepearlonly"))
        {
            BGShell.I.StartRun(); game.StageMotion("swim"); game.enabled = false;
            Place(player, new Vector3(0, T(player).position.y, 0), 2);
            game.OnCosmeticChanged("species", "sp_coral");
            Visual(player).State(Vector3.zero, 2, Color.red);
            yield return new WaitForSecondsRealtime(.4f);
            var renderer = T(player).Find("PlayerMesh").GetComponent<Renderer>();
            Check("transferred_matcaps_supported", renderer.sharedMaterial.shader.isSupported
                && renderer.sharedMaterial.GetTexture("_MatCap") && renderer.sharedMaterial.GetTexture("_SatinCap"));
            var properties = new MaterialPropertyBlock(); renderer.GetPropertyBlock(properties);
            Check("player_rejects_colored_state", properties.GetColor("_Color") == Color.white);
            Check("player_has_permanent_white_material", renderer.sharedMaterial.GetFloat("_PlayerPearl") == 1 && renderer.sharedMaterial.GetColor("_Color") == Color.white);
            Check("npc_material_is_independent", T(npcs[0]).Find("PlayerMesh").GetComponent<Renderer>().sharedMaterial != renderer.sharedMaterial);
            Place(npcs[0], T(player).position + Vector3.right * 2.8f, 1.2f);
            Visual(npcs[0]).State(Vector3.zero, 1.2f, new Color(.3f, .85f, .55f));
            yield return new WaitForSecondsRealtime(.2f);
            yield return Shot("pearl_white_player");
            Visual(player).ResetMotion(); game.ContinueRun();
            Visual(player).State(Vector3.zero, 2, Color.green);
            yield return null; renderer.GetPropertyBlock(properties);
            Check("continue_keeps_player_white", properties.GetColor("_Color") == Color.white);
            game.OnMenu(); game.StartRun();
            Visual(player).State(Vector3.zero, 1, Color.blue);
            yield return null; renderer.GetPropertyBlock(properties);
            Check("restart_keeps_player_white", properties.GetColor("_Color") == Color.white);
            Check("no_runtime_errors", errors == 0, "errors=" + errors);
            File.WriteAllLines(Path.Combine(output,"pearl.txt"), results);
            Application.logMessageReceived -= Observe; Application.Quit(failures == 0 ? 0 : 1);
            yield break;
        }
        UnityEngine.Random.InitState(731); BGShell.I.StartRun();
        if (BG.HasArg("-spermvillereleasefocus"))
        {
            game.enabled = false;
            yield return ReleaseChecks();
            yield return InterfaceChecks();
            Check("no_runtime_errors", errors == 0, "errors=" + errors);
            File.WriteAllLines(Path.Combine(output,"release.txt"), results);
            Application.logMessageReceived -= Observe; Application.Quit(failures == 0 ? 0 : 1);
            yield break;
        }
        using (var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"))
        using (var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
        {
            int maxDraws = 0, maxTris = 0; float age = 0; int highest = 1;
            while (age < 65f && game.DiagnosticPlaying && BGShell.I.Current == BGShell.State.Playing)
            {
                game.BotTick(); highest = Mathf.Max(highest, game.DiagnosticGeneration);
                float dt = Time.unscaledDeltaTime; age += dt;
                if (age > 3 && !game.DiagnosticChoosing && Time.timeScale > .99f)
                {
                    frames.Add(dt * 1000); maxDraws = Mathf.Max(maxDraws, (int)draws.LastValue); maxTris = Mathf.Max(maxTris, (int)tris.LastValue);
                }
                if (age > 8 && age - dt <= 8) yield return Shot("01_natural_play");
                if (highest > 1 && age > 28) break;
                yield return null;
            }
            Check("ordinary_play_finite", game.DiagnosticFinite);
            Check("ordinary_evolution_reachable", highest > 1, "generation=" + highest + " eaten=" + game.DiagnosticEaten + " seconds=" + age.ToString("F1"));
            frames.Sort();
            if (frames.Count > 0) results.Add("PROFILE desktop samples=" + frames.Count + " p95_ms=" + frames[(int)(frames.Count * .95f)].ToString("F2") + " peak_draws=" + maxDraws + " peak_triangles=" + maxTris);
            yield return Shot("02_progression");
        }

        // Controlled runtime cases use the actual actors, solver, motion and shaders.
        game.CleanupRun(); BGShell.I.CloseAllModals(); BGShell.I.ShowMenu(true); BGShell.I.StartRun();
        yield return new WaitForSecondsRealtime(.8f);
        Time.timeScale = 1; game.enabled = false;
        foreach (var actor in npcs) { Set(actor, "alive", false); Set(actor, "swallowedBy", null); T(actor).gameObject.SetActive(false); }
        foreach (Transform f in foods) f.gameObject.SetActive(false);
        object peer = npcs[0], third = npcs[1]; float y = T(player).position.y;
        var center = new Vector3(0, y, 0);
        Place(player, center, 1); Place(peer, center + Vector3.right * 1.1f, 1); Place(third, center + Vector3.right * 2.2f, 1);
        Set(player, "vel", Vector3.right * 5); Set(peer, "vel", Vector3.left * 3);
        for (int i = 0; i < 6; i++) Call("SolveContacts");
        float gap = Vector3.Distance(T(player).position, T(peer).position);
        Check("crowded_bodies_separate", gap >= 1.57f && Vector3.Distance(T(peer).position, T(third).position) >= 1.57f, "center_gap=" + gap);
        Check("contact_removes_closing_velocity", Vector3.Dot((Vector3)Get(player, "vel") - (Vector3)Get(peer, "vel"), (T(peer).position-T(player).position).normalized) <= .01f);
        Visual(player).State(Vector3.zero, 1, new Color(.96f,.97f,1)); Visual(peer).State(Vector3.zero, 1, DarwinGame.RelativeColor(1.02f));
        yield return new WaitForSecondsRealtime(.1f); yield return Shot("03_contact");
        T(third).gameObject.SetActive(false); Set(third, "alive", false);
        bool solid = true;
        Place(player, center-Vector3.right*3, 1); Place(peer, center+Vector3.right*3, 1);
        for (int tick = 0; tick < 60; tick++)
        {
            Set(player,"vel",Vector3.right*12.5f); Set(peer,"vel",Vector3.left*8);
            Call("Move", player, 1f/60); Call("Move", peer, 1f/60); Call("SolveContacts");
            solid &= Vector3.Distance(T(player).position,T(peer).position)>=1.575f;
        }
        Check("dash_contacts_do_not_tunnel", solid);

        Place(player, center, 2); Place(peer, center+Vector3.right*2.15f, .8f);
        Visual(player).State(Vector3.zero, 2, new Color(.96f,.97f,1)); Visual(peer).State(Vector3.zero, .8f, DarwinGame.RelativeColor(.4f));
        Call("Swallow", player, peer);
        for (int frame = 0; frame < 60; frame++)
        {
            Call("UpdateSwallow", peer, 1f/60);
            if (frame == 8) { Check("prey_stays_whole_while_membrane_reaches", T(peer).localScale.x > .75f); yield return Shot("04_engulf_reach"); }
            if (frame == 20) yield return Shot("05_engulf_enclose");
            if (frame == 34) yield return Shot("06_engulf_absorb");
            if (frame >= 54) break;
            yield return null;
        }
        Check("engulf_completes_and_releases_actor", Get(player,"engulfMeal")==null && Get(peer,"swallowedBy")==null);
        T(peer).gameObject.SetActive(false); Set(peer,"alive",false);

        var camera = Camera.main; var follow=camera.GetComponent<FingerAwareFollow>();
        float minPerceived=100, maxPerceived=0;
        foreach (float size in new[]{1f,3f,8f})
        {
            Place(player,center,size); Set(game,"playing",true); Set(game,"choosing",false); Set(game,"botActive",true); Set(game,"botDir",Vector3.right); Set(game,"graceT",100f);
            follow.BaseOffset = new Vector3(0,(float)Get(game,"camH")*Mathf.Pow(size,.72f)-y,0); follow.ResetFollow(true);
            game.enabled=true;
            // End-of-frame rendering and real input integration, without nearby food/AI.
            float begin=Time.time; Vector3 from=T(player).position;
            while(Time.time-begin<1.8f)
            {
                Set(game,"genAge",0f); Set(game,"genT",70f); Set(game,"pressureClock",100f);
                foreach(var actor in npcs) {Set(actor,"alive",false); T(actor).gameObject.SetActive(false);}
                foreach(Transform f in foods) f.gameObject.SetActive(false);
                yield return null;
            }
            game.enabled=false;
            float distance=Vector3.Distance(from,T(player).position), elapsed=Time.time-begin;
            float viewHeight=2*(camera.transform.position.y-y)*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            float perceived=distance/elapsed/viewHeight;
            minPerceived=Mathf.Min(minPerceived,perceived); maxPerceived=Mathf.Max(maxPerceived,perceived);
            Check("growth_swim_size_"+size, distance>size*5, "distance="+distance.ToString("F2")+" viewport_heights_per_sec="+perceived.ToString("F3"));
            if(size==3) yield return Shot("07_grown_swimming");
        }
        Check("perceived_speed_survives_zoom", minPerceived/maxPerceived>.65f, "min="+minPerceived+" max="+maxPerceived);
        var mesh=T(player).Find("PlayerMesh").GetComponent<MeshFilter>().sharedMesh;
        Check("smooth_membrane_resolution",mesh.vertexCount>=3000,"vertices="+mesh.vertexCount);
        Check("no_mouth_geometry", T(player).Find("Expressive eyes and eyelids") && !T(player).Find("Living eyes and mouth"));
        if (BG.HasArg("-spermvillereleasetest")) yield return ReleaseChecks();
        Check("no_runtime_errors", errors==0,"errors="+errors);
        File.WriteAllLines(Path.Combine(output,"feel.txt"),results);
        Application.logMessageReceived-=Observe; Application.Quit(failures==0?0:1);
    }

    void Mutation(string id, int level)
    {
        foreach (object mutation in (IList)Get(game, "muts"))
            if ((string)Get(mutation, "id") == id) Set(mutation, "lv", level);
    }
    void HideOthers()
    {
        foreach (object actor in npcs)
        {
            Set(actor, "alive", false); Set(actor, "swallowedBy", null); Set(actor, "engulfMeal", null);
            T(actor).gameObject.SetActive(false);
        }
        foreach (Transform f in foods) f.gameObject.SetActive(false);
    }
    IEnumerator ReleaseChecks()
    {
        game.enabled = false; Time.timeScale = 1; HideOthers();
        object peer = npcs[0], third = npcs[1];
        var center = new Vector3(0, T(player).position.y, 0);
        Set(game, "playing", true); Set(game, "choosing", false);
        // The real solver must start a meal at resting contact, including camouflage.
        for (int level = 0; level <= 2; level++)
        {
            Mutation("camo", level); Place(player, center, 2); Place(peer, center + Vector3.right * 2.58f, 1.25f);
            Call("SolveContacts");
            Check("camouflage_contact_feeds_" + level, Get(peer, "swallowedBy") == player);
            if (Get(peer, "swallowedBy") != null) Call("UpdateSwallow", peer, 1f);
        }
        Mutation("mouth", 3); Place(player, center, 1); Place(peer, center, 1.01f);
        Check("maximum_engulfing_never_eats_larger_actor", !(bool)Call("CanSwallow", player, peer));
        Mutation("mouth", 0); Place(player, center, 1.16f); Place(peer, center, 1);
        Check("player_uses_shared_size_threshold", (bool)Call("CanSwallow", player, peer));
        Place(third, center, 1.16f);
        Check("npc_uses_shared_size_threshold", (bool)Call("CanSwallow", third, peer));
        Place(third, center, 1);
        Check("equal_sizes_cannot_swallow", !(bool)Call("CanSwallow", third, peer));
        HideOthers(); Place(player, center, 1); Place(peer, center + Vector3.forward * 4f, 2);
        Set(peer, "entering", false); Set(peer, "wander", Vector3.right); Set(peer, "wanderT", 10f);
        Set(game, "graceT", 0f); Mutation("camo", 0); Call("Think", peer, true);
        float noticed = Vector3.Dot((Vector3)Get(peer, "desired"), Vector3.back);
        Mutation("camo", 2); Call("Think", peer, true);
        Check("camouflage_still_reduces_predator_awareness", noticed > .8f && Vector3.Dot((Vector3)Get(peer, "desired"), Vector3.back) < .5f);
        Place(peer, center + Vector3.right * 2, 1.6f); Set(game, "spikesLeft", 1);
        Call("Interact", peer, 2f);
        Check("spikes_prevent_one_swallow", (bool)Get(player, "alive") && (int)Get(game, "spikesLeft") == 0 && Get(player, "swallowedBy") == null);
        HideOthers(); Mutation("dash", 1); Set(game, "dashCd", 0f); Call("Dash");
        float dashCooldown = (float)Get(game, "dashCd"); Call("Dash");
        Check("dash_and_cooldown_work", (float)Get(game, "dashT") > .3f && dashCooldown > 2f && (float)Get(game, "dashCd") == dashCooldown);
        Set(game, "dashT", 0f); Mutation("dash", 0);
        Set(game, "botActive", true); Set(game, "botDir", Vector3.zero); Set(game, "graceT", 100f); Set(game, "genAge", 0f);
        Mutation("magnet", 3); Transform nutrient = (Transform)foods[0]; nutrient.position = center + Vector3.right * 1.3f; nutrient.gameObject.SetActive(true);
        Call("TickFrame", 1f / 60);
        Check("chemotaxis_draws_food_in", Vector3.Distance(nutrient.position, center) < 1.3f);
        Mutation("metab", 3); float areaBefore = (float)Get(player, "size") * (float)Get(player, "size");
        nutrient.position = center; Call("TickFrame", 1f / 60);
        float areaAfter = (float)Get(player, "size") * (float)Get(player, "size");
        Check("metabolism_applies_to_real_nutrient_capture", Mathf.Abs(areaAfter - areaBefore - SpermvilleEcologyPlan.NutrientArea(3)) < .0001f);
        Mutation("metab", 0); Mutation("magnet", 0); HideOthers();

        // Test actual render-frustum exclusion under moving cameras and varied zoom/size.
        var cam = Camera.main; var follow = cam.GetComponent<FingerAwareFollow>();
        follow.enabled = false; cam.GetComponent<FingerAwareFollowSafety>().enabled = false;
        bool allOutside = true;
        foreach (float height in new[] { 10f, 24f, 48f })
        foreach (float size in new[] { .45f, 1f, 3f })
        {
            cam.transform.position = center + new Vector3(5, height, -4);
            Place(peer, center + Vector3.right, size); Set(player, "vel", Vector3.forward * 10);
            Call("EnterFromOutside", peer);
            Visual(peer).State(Vector3.zero, size, Color.green);
            yield return null;
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            bool outside = !GeometryUtility.TestPlanesAABB(planes, Visual(peer).CameraBounds);
            Check("spawn_height_" + height + "_size_" + size, outside);
            allOutside &= outside;
        }
        Check("whole_body_spawns_outside_actual_zoomed_moving_camera", allOutside);
        HideOthers(); Place(player, center, 2); Set(player, "vel", Vector3.zero);
        cam.transform.position = center + Vector3.up * 11;
        cam.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        yield return new WaitForSecondsRealtime(1.7f);
        foreach (float swim in new[] { 0f, 4f, 10f })
        {
            Visual(player).State(Vector3.forward * swim, 2, Color.white);
            yield return new WaitForSecondsRealtime(.6f);
            for (int frame = 0; frame < 8; frame++)
            {
                yield return Shot("swim_" + swim + "_" + frame.ToString("00"));
                yield return new WaitForSecondsRealtime(.06f);
            }
        }

        Place(player, center, 1); Place(peer, center + Vector3.right, .6f);
        cam.transform.position = center + Vector3.up * 14;
        Call("EnterFromOutside", peer); Set(game, "botActive", true); Set(game, "botDir", Vector3.zero);
        Set(game, "graceT", 100f); Set(game, "genT", 70f); Set(game, "pressureClock", 100f);
        game.enabled = true;
        for (int frame = 0; frame < 16; frame++)
        {
            yield return Shot("spawn_entry_" + frame.ToString("00"));
            yield return new WaitForSecondsRealtime(.15f);
        }
        game.enabled = false; HideOthers(); cam.transform.position = center + Vector3.up * 11;

        // Enemy meals use the same intact-prey -> enclosing membrane -> absorption path.
        Place(player, center + Vector3.left * 30, 1);
        Place(peer, center, 2); Place(third, center + Vector3.right * 2.1f, .8f);
        Visual(peer).State(Vector3.zero, 2, new Color(.9f, .23f, .15f));
        Visual(third).State(Vector3.zero, .8f, new Color(.15f, .8f, .6f));
        Call("NpcVsNpc");
        Check("enemy_starts_visible_swallow", Get(third, "swallowedBy") == peer && T(third).gameObject.activeSelf);
        for (int frame = 0; frame < 9; frame++)
        {
            if (Get(third, "swallowedBy") != null) Call("UpdateSwallow", third, .1f);
            if (frame == 1) Check("enemy_victim_remains_intact_during_enclosure", T(third).localScale.x > .75f);
            yield return Shot("enemy_swallow_" + frame.ToString("00"));
            yield return new WaitForSecondsRealtime(.08f);
        }
        if (Get(third, "swallowedBy") != null) Call("UpdateSwallow", third, .1f);
        Check("enemy_swallow_releases_both_actors", Get(peer, "engulfMeal") == null && Get(third, "swallowedBy") == null);

        // Drive death through the real Update clock and shell, including pause/resume.
        HideOthers(); Place(player, center, 1); Place(peer, center + Vector3.right * 1.95f, 1.6f);
        Set(game, "graceT", 0f); Set(game, "genAge", 40f); Set(game, "playing", true);
        game.enabled = true; Call("Interact", peer, 1.95f);
        Check("predator_gains_same_meal_biomass", Mathf.Abs((float)Get(peer, "size") * (float)Get(peer, "size") - 1.6f * 1.6f - SpermvilleEcologyPlan.PreyArea(1, 1, 0)) < .0001f);
        Check("death_keeps_gameplay_visible_at_start", BGShell.I.Current == BGShell.State.Playing && Get(player, "swallowedBy") == peer);
        BGShell.I.Pause(); float biteAge = (float)Get(player, "biteAge");
        yield return new WaitForSecondsRealtime(.25f);
        Check("pause_freezes_death_sequence", (float)Get(player, "biteAge") == biteAge);
        BGShell.I.Resume();
        for (int frame = 0; frame < 12; frame++)
        {
            if ((float)Get(player, "biteAge") < .9f)
                Check("no_game_over_before_absorption_" + frame, BGShell.I.Current == BGShell.State.Playing);
            yield return Shot("death_" + frame.ToString("00"));
            yield return new WaitForSecondsRealtime(.1f);
        }
        yield return new WaitForSecondsRealtime(1f);
        Check("death_finishes_before_game_over", Get(player, "swallowedBy") == null && !T(player).gameObject.activeSelf
            && BGShell.I.Current != BGShell.State.Playing);
        yield return Shot("death_result");
        game.CleanupRun(); BGShell.I.CloseAllModals(); BGShell.I.ShowMenu();
    }

    IEnumerator InterfaceChecks()
    {
        game.enabled = true;
        yield return new WaitForSecondsRealtime(.4f); yield return Shot("ui_menu");
        Check("menu_returns_after_death", BGShell.I.Current == BGShell.State.Menu);
        foreach (string screen in new[] { "settings", "shop", "missions", "achievements", "discoveries" })
        {
            switch (screen)
            {
                case "settings": BGShell.I.OpenSettings(); break;
                case "shop": BGShell.I.OpenShop(); break;
                case "missions": BGShell.I.OpenMissions(); break;
                case "achievements": BGShell.I.OpenAchievements(); break;
                case "discoveries": BGShell.I.OpenDiscoveries(); break;
            }
            yield return new WaitForSecondsRealtime(.5f);
            Check("ui_" + screen + "_opens", BGShell.I.AnyModal); yield return Shot("ui_" + screen);
            BGShell.I.Back(); BGShell.I.CloseAllModals();
        }
        bool audio = true;
        foreach (string sound in new[] { "squish", "pop", "bonk", "whoosh", "success", "gameover" })
        {
            var clip = BGAudio.SynthClip(sound); var samples = new float[clip.samples * clip.channels];
            audio &= clip.GetData(samples, 0) && clip.length > .02f;
            float peak = 0; foreach (float sample in samples) { audio &= float.IsFinite(sample) && Mathf.Abs(sample) <= 1; peak = Mathf.Max(peak, Mathf.Abs(sample)); }
            audio &= peak > .01f;
        }
        Check("gameplay_audio_is_valid_and_non_silent", audio);
        BGAudio.PauseForAd(); bool paused = AudioListener.pause; BGAudio.ResumeAfterAd();
        Check("ad_audio_pause_restores", paused && !AudioListener.pause);
    }
}
