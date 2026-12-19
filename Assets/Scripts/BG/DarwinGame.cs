// Darwin's Blobs — eat, evolve, survive. Built on the original squishy blob visuals.
// Each generation: grow to the target size before time runs out (or starve). Bigger blobs eat you.
// Evolving lets you pick 1 of 3 mutations. The AI ecosystem hunts, flees and eats each other.
using System;
using System.Collections.Generic;
using BatGizmo;
using URandom = UnityEngine.Random;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.EventSystems;

public partial class DarwinGame : BGGame
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded += (s, m) => { if (s.name == "MainScene" && FindAnyObjectByType<DarwinGame>() == null) new GameObject("DarwinGame").AddComponent<DarwinGame>(); }; }

    class B
    {
        public Transform t; public float size; public Vector3 vel, wander; public float wanderT;
        public Renderer body; public TrailRenderer trail; public DarwinBlobVisual visual;
        public bool alive, formidable, entering; public Color col; public float fleeDur, fleeRest;
        public B swallowedBy, engulfMeal; public Vector3 biteStart; public float biteAge, biteSize;
        public int id, species, huntState; public float brainT, stateT;
        public Vector3 desired, strikeDir; public float swimMult;
    }
    class Mut { public string id, icon, name, desc; public int lv, max; }
    readonly List<Mut> muts = new List<Mut>
    {
        new Mut { id = "flagella", icon = "arrow", name = "Flagella", desc = "+15% swim speed", max = 4 },
        new Mut { id = "mouth", icon = "circle", name = "Engulfing", desc = "Absorb blobs closer to your size", max = 3 },
        new Mut { id = "spikes", icon = "star", name = "Spikes", desc = "Survive one bite per generation", max = 2 },
        new Mut { id = "dash", icon = "bolt", name = "Jet Dash", desc = "Tap to dash (shorter cooldown per level)", max = 3 },
        new Mut { id = "metab", icon = "heart", name = "Metabolism", desc = "+30% growth from food", max = 3 },
        new Mut { id = "camo", icon = "shield", name = "Camouflage", desc = "Predators notice you later", max = 2 },
        new Mut { id = "magnet", icon = "gem", name = "Chemotaxis", desc = "Food drifts toward you", max = 3 },
    };

    SpriteRenderer haloSr;
    B player; readonly List<B> npcs = new List<B>(); readonly List<Transform> food = new List<Transform>(); readonly List<Color> foodCol = new List<Color>();
    GameObject npcTemplate; Material foodMat; Camera cam; MaterialPropertyBlock mpb; Color playerColor;
    bool playing, choosing; int gen, eaten, foodEaten, spikesLeft, gen1EatenAtEnd; float genT, genLen, targetSize, startSize, dashCd, dashT, camH, ecologyViewHeight;
    int worldEpoch;
    static bool classicFixtureSeedApplied;
    TextMeshProUGUI genLabel, sizeLabel, scoreT, coinsT; Image growBar, timeBar; Button dashBtn; RectTransform cardLayer;
    Vector2 origin; bool drag; Vector3 inputDir;
    readonly MovementPointer movementPointer = new MovementPointer();
    FingerAwareFollow fingerCamera;
    float runAge; int worldSeed; B tutorialPredator; float avoidStartDistance;
    bool evolutionCommitted, lineageMilestonePending;
    float pressureClock;
    bool dying; string deathReason; float deathSettle;
    const float SwallowSeconds = .9f;
    TextMeshProUGUI announcement;
    const int FoodCount = 90;
    public int DiagnosticGeneration => gen;
    public int DiagnosticEaten => eaten;
    public int DiagnosticGen1Eaten => gen1EatenAtEnd;
    public bool DiagnosticPlaying => playing;
    public bool DiagnosticFinite
    {
        get
        {
            if (!Finite(player)) return false;
            foreach (var n in npcs) if (!Finite(n)) return false;
            foreach (var f in food) if (!float.IsFinite(f.position.x) || !float.IsFinite(f.position.z)) return false;
            return true;
        }
    }
    static bool Finite(B b) => b != null && float.IsFinite(b.t.position.x) && float.IsFinite(b.t.position.z) && float.IsFinite(b.size) && float.IsFinite(b.vel.sqrMagnitude);

    // One opaque, animated microscope pass. All gameplay positions remain in the water plane.
    DarwinMicrocosm microcosm;
    int habitat, encounterMask, hunterTells, hunterLunges, bloomCollected, bloomSerial;
    float genAge, thinkClock, hudClock, foodChainClock, lineageScale = 1f, graceT, cystT;
    Vector3 bloomCenter, currentDir;
    bool bloomActive;
    int genFoodStart, shoalMeals, evadedLunges; float currentRide;
    TextMeshProUGUI habitatLabel, ecologyLabel;
    SpriteRenderer cystHalo;
    readonly Matrix4x4[] foodMatrices = new Matrix4x4[FoodCount];
    readonly Vector4[] foodColors = new Vector4[FoodCount];
    MaterialPropertyBlock foodBlock;
    Mesh nutrientMesh;
    string cachedGenText;
    int cachedScore = -1, cachedCoins = -1;
    const int CystIndex = FoodCount - 1;
    public int DiagnosticEncounter => habitat;
    public int DiagnosticEncounterMask => encounterMask;
    public int DiagnosticHunterTells => hunterTells;
    public int DiagnosticHunterLunges => hunterLunges;
    public int DiagnosticBloomCollected => bloomCollected;
    public float DiagnosticCurrentStrength => CurrentAt(player.t.position).magnitude;
    public bool DiagnosticChoosing => choosing;
    public DarwinBlobVisual DiagnosticPlayerVisual => player.visual;
    public float DiagnosticGenerationAge => genAge;
    public float DiagnosticMinimumStageSeconds => MinimumStageSeconds;
    public float DiagnosticSwimSpeed => BaseSpeed(player.size) * (1 + .15f * Lv("flagella"));
    float MinimumStageSeconds => SpermvilleEcologyPlan.AdaptationSeconds(gen);
    bool EvolutionGoalsMet => playing && !choosing && !evolutionCommitted && player.alive
        && genAge >= MinimumStageSeconds && player.size >= targetSize && ObjectiveReady;
    bool EvolutionReady => EvolutionGoalsMet && !MealsInProgress;
    // Once the last goal is met, finish existing bites before changing the view.
    // New background feeding could otherwise postpone evolution indefinitely.
    bool SettlingEvolution => seededEcology == null && EvolutionGoalsMet;
    bool MealsInProgress
    {
        get { if (player.engulfMeal != null) return true; foreach (var n in npcs) if (n.engulfMeal != null) return true; return false; }
    }
    bool LearningFirstGeneration => gen == 1 && flow != null && !flow.Done;

    // ---- tutorial ----
    BGTutorialFlow flow;
    bool tutAvoidShown, tutGrowShown;

    void Awake()
    {
        BGUI.EnsureEventSystem();
        var pc = FindAnyObjectByType<PlayerControl>(); pc.enabled = false;
        foreach (var r in pc.GetComponentsInChildren<Rigidbody>()) { r.isKinematic = true; }
        foreach (var c in pc.GetComponentsInChildren<Collider>()) c.enabled = false;
        player = MakeB(pc.transform, 1f); player.visual.SetPlayerAppearance(); playerColor = Color.white;
        foreach (var s in FindObjectsByType<Spawner>(FindObjectsSortMode.None)) s.enabled = false;
        var cf = FindAnyObjectByType<CameraFollow>(); if (cf) cf.enabled = false;
        cam = Camera.main; cam.gameObject.AddComponent<BGShake>(); camH = cam.transform.position.y;
        ecologyViewHeight = camH;
        fingerCamera = cam.gameObject.AddComponent<FingerAwareFollow>();
        fingerCamera.Target = player.t;
        fingerCamera.BaseOffset = new Vector3(0, camH, 0);
        fingerCamera.DeformationBounds = () => player.visual.CameraBounds;
        fingerCamera.ResetFollow(false);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.006f, .014f, .035f);
        // The legacy opaque ground was above every procedural layer and hid them completely.
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.transform.lossyScale.sqrMagnitude > 10000f) r.enabled = false;
        mpb = new MaterialPropertyBlock();
        var others = FindObjectsByType<OtherBlob>(FindObjectsSortMode.None);
        foreach (var o in others) { o.enabled = false; foreach (var r in o.GetComponentsInChildren<Rigidbody>()) r.isKinematic = true; foreach (var c in o.GetComponentsInChildren<Collider>()) c.enabled = false; }
        npcTemplate = others.Length > 0 ? others[0].gameObject : null;
        var roots = new List<Transform>();
        foreach (var o in others) roots.Add(o.transform);
        // Clone the original, before attaching runtime visual components and their child meshes.
        while (roots.Count < 30 && npcTemplate) roots.Add(Instantiate(npcTemplate).transform);
        foreach (var t in roots) npcs.Add(MakeB(t, 1f));
        RenderSettings.ambientLight = new Color(0.45f, 0.5f, 0.55f);
        foodMat = new Material(Resources.Load<Material>("DarwinNutrients")) { name = "Instanced nutrient organelles", enableInstancing = true };
        foodBlock = new MaterialPropertyBlock(); nutrientMesh = MakeNutrientMesh();
        for (int i = 0; i < FoodCount; i++)
        {
            var f = new GameObject("Nutrient " + i);
            f.transform.localScale = Vector3.one * 0.22f; food.Add(f.transform); foodCol.Add(Color.HSVToRGB(URandom.Range(0.1f, 0.55f), 0.6f, 1f));
        }
        var halo = new GameObject("Halo"); halo.transform.SetParent(player.t, false); halo.transform.localPosition = new Vector3(0, -0.32f, 0); halo.transform.localRotation = Quaternion.Euler(90, 0, 0);
        haloSr = halo.AddComponent<SpriteRenderer>(); haloSr.sprite = BGUI.Sprite("ring"); haloSr.color = new Color(1, 1, 1, 0.5f); halo.transform.localScale = Vector3.one * 1.9f;
        var cyst = new GameObject("Golden cyst beacon"); cyst.transform.rotation = Quaternion.Euler(90, 0, 0);
        cystHalo = cyst.AddComponent<SpriteRenderer>(); cystHalo.sprite = BGUI.Sprite("ring"); cystHalo.color = new Color(1f, .8f, .25f, .65f);
        microcosm = DarwinMicrocosm.Attach(cam, player.t);
        ApplyCosmetics();
        ResetWorld(1f);
        BGShell.Create(this);
    }

    // ============================================================ WORLD
    B MakeB(Transform t, float size)
    {
        var b = new B { t = t, size = size, alive = true, id = npcs.Count, body = t.Find("PlayerMesh") ? t.Find("PlayerMesh").GetComponent<Renderer>() : t.GetComponentInChildren<Renderer>(), trail = t.GetComponent<TrailRenderer>() };
        foreach (var bl in t.GetComponents<Blob>()) bl.enabled = false;
        b.visual = DarwinBlobVisual.Attach(t, npcs.Count + (player == null ? 0 : 1));
        return b;
    }
    void ApplyCosmetics()
    {
        playerColor = Color.white;
        Tint(player, playerColor);
    }
    public override void OnCosmeticChanged(string slot, string itemId) => ApplyCosmetics();
    void Tint(B b, Color c)
    {
        if (b.visual) b.visual.State(b.vel, b.size, c, b == player ? 0 : c.r > c.g * 1.5f ? 1 : 0);
    }

    void ResetWorld(float pSize)
    {
        player.size = startSize = pSize; player.t.position = new Vector3(0, player.t.position.y, 0); player.vel = Vector3.zero;
        player.alive = true; player.swallowedBy = player.engulfMeal = null; bloomActive = false; cystT = 0; graceT = 4f;
        cam.transform.position = new Vector3(0, camH, 0);
        ecologyViewHeight = camH;
        player.t.localScale = Vector3.one * pSize; player.visual.ResetMotion();
        // Fit only the fresh size and freshly reset connected membrane controls;
        // a prior long-tail/teleport pose must not reserve the new run's zoom.
        ResetPlayerCamera();
        for (int i = 0; i < npcs.Count; i++)
        {
            var n = npcs[i]; Respawn(n, true);
            // A legible starting shoal: green prey occupies the visible water; red hunters
            // start beyond it. An unlucky spawn cannot kill a player before they can react.
            if (i < 10)
            {
                float a = i * 2.399963f; float d = 2.5f + (i % 4) * .75f;
                n.t.position = player.t.position + new Vector3(Mathf.Cos(a) * d * .72f, 0, Mathf.Sin(a) * d);
                n.size = pSize * (.51f + (i % 3) * .055f);
                n.vel = Vector3.zero; n.wander = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                n.t.localScale = Vector3.one * n.size;
            }
            else if (i == 10)
            {
                n.size = pSize * 1.45f; n.t.localScale = Vector3.one * n.size;
                n.t.position = player.t.position + new Vector3(-4.2f, 0, 5.4f) * pSize;
                n.vel = Vector3.zero;
            }
            EnterFromOutside(n);
        }
        for (int i = 0; i < food.Count; i++) RespawnFood(i, true);
    }
    Vector2 ViewHalf => cam.orthographic ? new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize) : new Vector2(cam.aspect, 1f) * Mathf.Max(5f, ecologyViewHeight - player.t.position.y) * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
    float ViewRadius => ViewHalf.y;
    void Respawn(B n, bool anywhere)
    {
        if (seededEcology != null) { RespawnSeededCreature(n); return; }
        float ang = URandom.value * Mathf.PI * 2; var half = ViewHalf;
        float dist = anywhere ? URandom.Range(.55f, 1.5f) : URandom.Range(1.18f, 1.5f);
        var p = player.t.position + new Vector3(Mathf.Cos(ang) * half.x, 0, Mathf.Sin(ang) * half.y) * dist;
        n.t.position = p; n.alive = true; n.swallowedBy = n.engulfMeal = null; n.t.gameObject.SetActive(true);
        // Prey is a stable ecosystem resource, not a multiplicative copy of the player's
        // current size. The old relative respawns fed an escalating growth/zoom loop.
        float ps = Mathf.Max(.8f, startSize); float roll = URandom.value;
        float preyChance = gen <= 1 ? .72f : Mathf.Lerp(.63f, .49f, Mathf.Clamp01((gen - 2) / 6f));
        n.size = roll < preyChance ? URandom.Range(.38f, .72f) * ps : roll < .82f ? URandom.Range(.9f, 1.08f) * ps : URandom.Range(1.3f, 1.65f) * ps;
        if (n.id >= npcs.Count - 3 && npcs.Count > 5) n.size = player.size * URandom.Range(1.3f, 1.55f);
        if (anywhere && n.size > ps * 1.15f)
        {
            float safe = Mathf.Max(half.x * 1.25f, ps * 7f);
            var away = p - player.t.position;
            if (away.magnitude < safe) n.t.position = player.t.position + away.normalized * safe;
        }
        n.col = Color.HSVToRGB(URandom.Range(0f, 1f), 0.55f, 0.95f); n.wander = URandom.insideUnitSphere; n.wander.y = 0;
        n.fleeDur = n.fleeRest = 0f; n.vel = Vector3.zero; n.t.localScale = Vector3.one * n.size;
        n.species = SpeciesFor(n.id); n.huntState = 0; n.stateT = 0; n.brainT = n.id * .006f;
        n.formidable = n.size > player.size * 1.15f && n.species >= 3;
        n.visual.SetEcologyStyle(n.species);
        n.visual.ResetMotion(); Tint(n, n.col);
        if (n.trail) n.trail.Clear();
        EnterFromOutside(n);
    }

    // Intersect the actual camera's corner rays with the swimming plane. Unlike an
    // ellipse about the player this also covers portrait corners, follow lag and zoom.
    void EnterFromOutside(B n)
    {
        var plane = new Plane(Vector3.up, new Vector3(0, player.t.position.y, 0));
        var bounds = new Bounds(player.t.position, Vector3.zero);
        for (int i = 0; i < 4; i++)
        {
            var ray = cam.ViewportPointToRay(new Vector3(i & 1, (i >> 1) & 1, 0));
            if (plane.Raycast(ray, out float distance)) bounds.Encapsulate(ray.GetPoint(distance));
        }
        // Include the pending growth zoom and some camera travel before the next frame.
        var futureHalf = new Vector2(cam.aspect, 1) * Mathf.Max(5, GrowthViewHeight - player.t.position.y)
            * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
        bounds.Encapsulate(player.t.position + new Vector3(futureHalf.x, 0, futureHalf.y));
        bounds.Encapsulate(player.t.position - new Vector3(futureHalf.x, 0, futureHalf.y));
        float margin = n.size * 4.7f + Mathf.Max(1f, player.vel.magnitude * .4f);
        bounds.Expand(new Vector3(margin * 2, 0, margin * 2));
        Vector3 direction = n.t.position - bounds.center; direction.y = 0;
        if (direction.sqrMagnitude < .01f) direction = Quaternion.Euler(0, n.id * 137.5f, 0) * Vector3.forward;
        direction.Normalize();
        float edge = Mathf.Min(bounds.extents.x / Mathf.Max(.0001f, Mathf.Abs(direction.x)),
            bounds.extents.z / Mathf.Max(.0001f, Mathf.Abs(direction.z)));
        n.t.position = bounds.center + direction * edge;
        n.t.position = new Vector3(n.t.position.x, player.t.position.y, n.t.position.z);
        n.wander = n.desired = -direction; n.entering = true;
        n.t.rotation = Quaternion.LookRotation(-direction);
        n.vel = -direction * BaseSpeed(n.size) * .52f;
        n.visual.ResetMotion();
    }

    bool OutsideRecycleRange(B n)
    {
        var v = cam.WorldToViewportPoint(n.t.position);
        float padding = (n.size * 5f + 2f) / Mathf.Max(1f, ViewRadius * 2);
        float paddingX = padding / Mathf.Max(.2f, cam.aspect);
        return v.z < 0 || v.x < -1f - paddingX || v.x > 2f + paddingX || v.y < -1f - padding || v.y > 2f + padding;
    }
    void RespawnFood(int i, bool anywhere)
    {
        if (seededEcology != null) { RespawnSeededFood(i); return; }
        var half = ViewHalf; float ang = URandom.value * Mathf.PI * 2; float d = anywhere ? Mathf.Sqrt(URandom.Range(.01f, 1.4f)) : URandom.Range(1.1f, 1.5f);
        food[i].position = player.t.position + new Vector3(Mathf.Cos(ang) * half.x * d, 0, Mathf.Sin(ang) * half.y * d);
        if (bloomActive && i < 36)
        {
            float a = i * 2.399963f + bloomSerial; float radius = .25f + Mathf.Sqrt(i / 36f) * 2.1f;
            food[i].position = bloomCenter + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
        }
        food[i].gameObject.SetActive(i != CystIndex || cystT > 0);
    }

    // ============================================================ FLOW
    public override void OnMenu()
    {
        CloseReef();RetireHatchling();
        ClearSeededEcology();
        seededEcologySelection = null;
        worldEpoch++;
        playing = dying = false; if (flow != null) flow.HideHand(); if (cardLayer) Destroy(cardLayer.gameObject);
        choosing = false; Time.timeScale = 1; player.alive = true; player.t.gameObject.SetActive(true);
        ResetWorld(1f);
    }
    public override void StartRun()
    {
        CloseReef();RetireHatchling();
        movementPointer.Clear(); fingerCamera.SetPointer(false, Vector2.zero);
        ecologyViewHeight = camH;
        worldEpoch++;
        dying = false;
        foreach (var m in muts) m.lv = 0;
        eaten = foodEaten = 0; dashCd = dashT = runAge = 0; drag = false; inputDir = Vector3.zero; motionMode = null;
        lineageMilestonePending = evolutionCommitted = false;
        gen = 1; lineageScale = 1; hunterTells = hunterLunges = bloomCollected = encounterMask = bloomSerial = 0;
        if (StartSeededEcology()) { ResetPlayerCamera(); return; }
        // Stabilize the ordinary tutorial fixture without changing Classic or its retry.
        if (!classicFixtureSeedApplied && BGAutoTest.Started && BG.HasArg("-bgautotest") && BG.HasArg("-darwinclassicseed"))
        {
            const int seed = 731;
            if (BG.ArgValue("-darwinclassicseed") != "731" ||
                Array.FindAll(Environment.GetCommandLineArgs(), arg => arg == "-darwinclassicseed").Length != 1)
            {
                Debug.LogError("BG_RESULT darwin_classic_fixture_seed invalid; expected a single value of 731");
                Application.Quit(1);
                return;
            }
            URandom.InitState(seed);
            classicFixtureSeedApplied = true;
            Debug.Log("BG_RESULT darwin_classic_fixture_seed=731");
        }
        worldSeed = URandom.Range(1, int.MaxValue); gen1EatenAtEnd = 0; ResetWorld(1f); player.t.gameObject.SetActive(true); player.alive = true;
        tutAvoidShown = false; tutGrowShown = false;
        // Set up 4-step tutorial flow
        flow = BGTutorialFlow.Begin("darwin", 4);
        playing = true; StartGen(1);
    }
    void StartGen(int g)
    {
        if (g > 1) { RecenterGeneration(); ecologyViewHeight = camH; ResetPlayerCamera(); }
        gen = g; evolutionCommitted = false; startSize = player.size;
        targetSize = player.size * (seededEcology == null
            ? BGRemote.F("darwin_growth_per_gen", 1.6f) + Mathf.Min(.2f, Mathf.Max(0, g - 1) * .02f)
            : SpermvilleEcologyPlan.TargetSize(g));
        genLen = seededEcology == null ? BGRemote.F("darwin_gen_seconds", 70f) : 70f; genT = genLen; spikesLeft = Lv("spikes");
        BeginHabitat();
        if(seededEcology==null)BeginReef();
        if (hatchling && hatchling.gameObject.activeSelf)
        {
            hatchling.transform.position = player.t.position - player.t.forward * player.size;
            hatchling.ResetMotion();
            forageIndex = -1; forageRest = 1;
        }
        if (seededEcology == null) BGRun.Max("generation", g);
        AnnounceGeneration(g);
        if (microcosm) microcosm.SetHabitat(seededEcology == null ? worldSeed : SeededVisualSeed, g, habitat);
        UpdateHud();
    }
    void AnnounceGeneration(int g)
    {
        if (!BGShell.I) return;
        if (announcement) Destroy(announcement.gameObject);
        announcement = BGUI.Label(BGShell.I.Root, BGLoc.F("gen_n", "GENERATION {0}", g), 86, BGUI.Accent, TextAlignmentOptions.Center, true, "Generation announcement");
        BGUI.Place(announcement.rectTransform, new Vector2(.5f, .235f), new Vector2(880, 108), Vector2.zero);
        announcement.textWrappingMode = TextWrappingModes.NoWrap; announcement.enableAutoSizing = true; announcement.fontSizeMin = 34; announcement.fontSizeMax = 51; announcement.raycastTarget = false;
        var a = announcement;
        BGTween.Run(1.4f, k => { if (a) { a.color = new Color(BGUI.Accent.r, BGUI.Accent.g, BGUI.Accent.b, 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.6f, 1f, k))); a.rectTransform.anchoredPosition = new Vector2(0, 45f * k); } }, Ease.Linear, () => { if (a) Destroy(a.gameObject); });
    }
    public override void ContinueRun() { worldEpoch++; dying = false; playing = true; player.alive = true; player.swallowedBy = player.engulfMeal = null; player.t.gameObject.SetActive(true); player.t.localScale = Vector3.one * player.size; player.visual.ResetMotion(); graceT = 3f; genT = Mathf.Max(genT, 25f); tutAvoidShown = tutGrowShown = false; ClearNear(6f); BGAudio.Synth("powerup"); }
    void ClearNear(float r) { foreach (var n in npcs) if (n.size > player.size && (n.t.position - player.t.position).magnitude < r * player.size) Respawn(n, false); }
    public override void CleanupRun()
    {
        CloseReef();RetireHatchling();
        movementPointer.Clear(); fingerCamera.SetPointer(false, Vector2.zero);
        bool wasSeeded = seededEcology != null;
        ClearSeededEcology();
        worldEpoch++; playing = dying = false; choosing = false; Time.timeScale = 1;
        if (cardLayer) Destroy(cardLayer.gameObject);
        if (flow != null) flow.HideHand();
        if (!wasSeeded) BGSave.Flush();
    }
    public override string LossHint(string reason) => reason == "eaten" ? BGLoc.T("loss_eaten", "Eat smaller prey. Keep your distance from larger blobs.") : BGLoc.T("loss_starved", "The generation clock ran out. Grow, finish the habitat goal and survive the adaptation time.");
    public override string ContinueDescription => BGLoc.T("continue_benefit", "Keep growth · at least 25 seconds · clear nearby threats");
    public override string GameOverTitle => BGLoc.T("extinct", "EXTINCT!");
    public override string ResultsExtra() => BGLoc.F("dar_results", "Generation {0}  •  Blobs eaten {1}  •  Size {2}", gen, eaten, (player.size * lineageScale).ToString("0.0"));
    public override void SetPaused(bool p)
    {
        movementPointer.Clear(); fingerCamera.SetPointer(false, Vector2.zero);
        // A pause must preserve the player's mutation choice.
        if (choosing && cardLayer) cardLayer.gameObject.SetActive(!p);
        if (seededResultLayer) seededResultLayer.gameObject.SetActive(!p);
        if (seededEcology != null) seedClock.Suspend();
        if (p) { drag = false; inputDir = botDir = Vector3.zero; }
        Time.timeScale = p || choosing ? 0 : 1;
        if (flow != null) { if (p) flow.HideHand(); else { tutAvoidShown = false; tutGrowShown = false; } }
    }
    int Lv(string id) { foreach (var m in muts) if (m.id == id) return m.lv; return 0; }

    // ============================================================ UPDATE
    void Update()
    {
        if (!BGShell.I) return;
        float dt = Time.deltaTime;
        if(revealing){SwimPast(dt);return;}
        if (dying)
        {
            if (BGShell.I.Current != BGShell.State.Playing || dt <= 0) return;
            if (player.swallowedBy != null)
            {
                var eater = player.swallowedBy;
                eater.t.localScale = Vector3.Lerp(eater.t.localScale, Vector3.one * eater.size, 1f - Mathf.Exp(-dt * 6f));
                eater.visual.State(Vector3.zero, eater.size, RelativeColor(eater.size / player.size), 1f);
                UpdateSwallow(player, Mathf.Min(dt, .05f));
            }
            else if ((deathSettle -= dt) <= 0) FinishDeath();
            return;
        }
        if (seededEcology == null)
        {
            // Bounded motion steps prevent dashes and low-frame-rate contacts tunnelling.
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Min(dt, .1f) / (1f / 60f)));
            for (int i = 0; i < steps; i++) TickFrame(Mathf.Min(dt, .1f) / steps);
            return;
        }
        if (lineageMilestonePending)
        {
            // Recover at the third choice boundary before any fourth-visit input or motion.
            // The SDK admits the real card using the same fixed-step clock as adaptation.
            seedClock.Suspend();
            if (SeededMotionActive && TryLineageMilestone(ResumeSeededMilestone)) seededMilestones++;
            return;
        }
        // Unlike Unity's capped gameplay delta, the foreground clock retains the
        // whole elapsed interval. Fixed slices keep native overlap tests from tunnelling.
        seedClock.Observe(Time.realtimeSinceStartupAsDouble, SeededMotionActive);
        if (SeededMotionActive && seedFixtureInput == null) ReadInput(Time.unscaledDeltaTime);
        while (SeededMotionActive && seedClock.TryStep()) TickFrame((float)SpermvilleEcologyPlan.FixedStep);
        if (!SeededMotionActive) seedClock.Suspend();
    }

    bool SeededMotionActive => SeededForeground && playing && !choosing && Time.timeScale > 0 &&
        BGShell.I.Current == BGShell.State.Playing && !BGShell.I.AnyModal && !BGAds.AdShowing;

    bool TryLineageMilestone(Action resume = null)
    {
        if (!BGShell.I.TryMilestone(
            BGLoc.T("dar_lineage_title", "A NEW BRANCH OF LIFE"),
            BGLoc.F("dar_lineage_detail", "{0} adaptations. Breathe before the next habitat.", gen - 1), resume))
            return false;
        lineageMilestonePending = false;
        return true;
    }

    void TickFrame(float dt)
    {
        if(revealing)return;
        bool live = playing && !choosing && BGShell.I.Current == BGShell.State.Playing;
        if (BGShell.I.Current == BGShell.State.Paused || BGShell.I.Current == BGShell.State.Recovery || choosing) return;
        if (live && seededEcology == null && lineageMilestonePending && TryLineageMilestone()) return;
        if (!live) inputDir = new Vector3(Mathf.Sin(Time.time * 0.4f), 0, Mathf.Cos(Time.time * 0.3f));
        else if (seededEcology == null) ReadInput(dt);
        else if (seedFixtureInput != null) { botDir = seedFixtureInput(); ReadInput(dt); }
        if (live)
        {
            if (seededEcology != null) seededActiveSeconds += dt;
            genAge += dt; graceT = Mathf.Max(0, graceT - dt); TickHabitat(dt);
        }
        // player motion
        float spd = BaseSpeed(player.size) * (1 + 0.15f * Lv("flagella")) * (dashT > 0 ? 2.6f : 1f) * (live ? 1f : 0.5f);
        player.vel = Vector3.Lerp(player.vel, inputDir * spd, 1f - Mathf.Exp(-dt * (10f + Lv("flagella"))));
        if (player.alive) Move(player, dt);
        Tint(player, playerColor);
        if (dashT > 0) dashT -= dt; if (dashCd > 0) dashCd -= dt;
        if (dashBtn) dashBtn.gameObject.SetActive(live && Lv("dash") > 0);
        if(live && seededEcology==null)TickReef(dt);
        TickCreatures(dt, live);
        SolveContacts();
        if (dying) return;
        if (live && seededEcology == null && hatchling && hatchling.gameObject.activeSelf) SwimHatchling(dt);
        // food
        float mag = Lv("magnet");
        for (int i = 0; i < food.Count; i++)
        {
            var f = food[i]; if (!f.gameObject.activeSelf) continue;
            var tf = f.position - player.t.position; tf.y = 0; float df = tf.magnitude;
            if (mag > 0 && df < 3f + 1.5f * mag) f.position -= tf.normalized * dt * (2f + mag);
            if (live && habitat == 2) f.position += CurrentAt(f.position) * dt * .6f;
            if (df < SpermvilleEcologyPlan.CaptureRadius(player.size, i == CystIndex) && live && playing)
            {
                if (i == CystIndex) CollectCyst();
                else
                {
                    Grow(player, SpermvilleEcologyPlan.NutrientArea(Lv("metab"))); player.visual.Swallow(.35f); foodEaten++;
                    if (seededEcology == null) { BGRun.Add("food"); BGRun.Score += 1; }
                    BGAudio.Synth("pop", .18f, 1.4f + URandom.value * .4f); RespawnFood(i, false);
                }
            }
            else if (df > ViewRadius * 2f) RespawnFood(i, false);
            f.position = new Vector3(f.position.x, player.t.position.y, f.position.z);
        }
        if (haloSr) { haloSr.color = new Color(1, 1, 1, live ? 0.35f + 0.25f * Mathf.Sin(Time.time * 4f) : 0f); }
        // Spawn/capture scale keeps the former camera-height law on the exact
        // gameplay tick clock. Rendered camera easing cannot alter the ecology.
        float legacyHeight = GrowthViewHeight;
        ecologyViewHeight = Mathf.Lerp(ecologyViewHeight, legacyHeight, dt * 4f);
        if (microcosm)
        {
            microcosm.SetCurrent(currentDir, genAge, playing && gen >= 3 && (habitat == 2 || gen > 6 && habitat == 4));
            microcosm.Tick(dt);
        }
        if (!live || !playing) return;
        if ((flow == null || flow.Step >= 3) && !SettlingEvolution) genT -= dt;
        runAge += dt;
        // tutorial steps
        UpdateTutorial(dt);
        if (seededEcology != null && seededActiveSeconds > SpermvilleEcologyPlan.RunLimit)
            EndSeededEcology(SeededEcologyResult.TimeLimit);
        else if (EvolutionReady) Evolve();
        else if (genT <= 0) Die("starved");
        hudClock -= dt; if (hudClock <= 0) { hudClock = .1f; UpdateHud(); }
    }

    // Instanced draws must be submitted on every rendered frame, including paused cards.
    void LateUpdate()
    {
        // Camera follows rendered frames, independent of fixed ecology catch-up.
        // Preserve the original growth zoom and all ecology positions/timing.
        if(revealing)return;
        float h = GrowthViewHeight;
        if(reef && reef.gameObject.activeSelf && playing)
        {
            if(BGSettings.ReducedMotion || LearningFirstGeneration)cam.transform.rotation=above;
            else
            {
                float sweep=Mathf.Clamp(player.vel.x/BaseSpeed(player.size),-1,1);
                var desired=above*Quaternion.Euler(0,0,-sweep*4);
                cam.transform.rotation=Quaternion.Slerp(cam.transform.rotation,desired,1-Mathf.Exp(-Time.deltaTime*4));
                h+=(h-player.t.position.y)*(.24f*Mathf.Sin(tide*Mathf.PI)+.055f*Mathf.Sin(genAge*1.52f));
            }
        }
        fingerCamera.BaseOffset = new Vector3(0, h - player.t.position.y, 0);
        fingerCamera.BodyRadius = player.size * 1.15f;
        fingerCamera.MotionAllowed = Time.timeScale > 0 && !choosing && BGShell.I && !BGShell.I.AnyModal &&
            BGShell.I.Current != BGShell.State.Paused && BGShell.I.Current != BGShell.State.Recovery;
        if (!fingerCamera.MotionAllowed) { movementPointer.Clear(); drag = false; fingerCamera.SetPointer(false, Vector2.zero); }
        RenderFood();
    }
    void ResetPlayerCamera()
    {
        movementPointer.Clear();
        // Reset against the new actor scale and its new desired height. Keeping
        // the prior generation's offset would retain its zoom even with new bounds.
        fingerCamera.BaseOffset = new Vector3(0, GrowthViewHeight - player.t.position.y, 0);
        fingerCamera.BodyRadius = player.size * 1.15f;
        fingerCamera.ResetFollow(false);
    }

    // ============================================================ TUTORIAL
    void UpdateTutorial(float dt)
    {
        if (flow == null) return;
        // Step 0: drag to swim – shown immediately at start, completed when player moves
        if (flow.NeedsShow(0))
        {
            // Show drag gesture toward nearest food
            Transform nearestFood = NearestFood();
            Func<Vector2> foodAnchor = nearestFood
                ? BGHand.AtWorld(nearestFood, cam)
                : BGHand.AtViewport(0.5f, 0.6f);
            flow.Show(BGHand.Drag(BGShell.I.Hud,
                BGHand.AtWorld(player.t, cam),
                foodAnchor,
                BGLoc.T("tut_dar_swim", "Drag to swim!")).SetCaptionViewport(.5f, .22f));
        }
        else if (flow.Is(0) && inputDir.sqrMagnitude > 0.3f && flow.Hand != null && flow.Hand.Age > 1.2f)
        {
            flow.Complete(); BGSave.Flush();
        }

        // Step 1: eat a smaller blob – shown when one is nearby
        if (flow.NeedsShow(1))
        {
            B prey = NearestPrey();
            if (prey != null)
            {
                flow.Show(BGHand.Tap(BGShell.I.Hud,
                    BGHand.AtWorld(prey.t, cam),
                    BGLoc.T("tut_dar_eat", "Eat smaller blobs")).CaptionOnly().SetCaptionViewport(.5f, .22f));
            }
        }
        else if (flow.Is(1) && eaten > 0 && flow.Hand != null && flow.Hand.Age > 1.2f)
        {
            flow.Complete(); BGSave.Flush();
        }

        // Step 2: avoid larger blobs – shown when a predator first gets close
        if (flow.NeedsShow(2) && !tutAvoidShown)
        {
            B predator = NearestPredator();
            if (predator != null)
            {
                tutAvoidShown = true;
                tutorialPredator = predator; avoidStartDistance = (predator.t.position - player.t.position).magnitude;
                flow.Show(BGHand.Tap(BGShell.I.Hud,
                    BGHand.AtWorld(predator.t, cam),
                    BGLoc.T("tut_dar_avoid", "Swim away from larger blobs")).CaptionOnly().SetCaptionViewport(.5f, .22f));
            }
        }
        else if (flow.Is(2) && flow.Hand != null && flow.Hand.Age > 1.2f && tutorialPredator != null && inputDir.sqrMagnitude > .1f && (tutorialPredator.t.position - player.t.position).magnitude > avoidStartDistance + .8f)
        {
            // Complete on an actual escape, including after a pause/resume.
            flow.Complete(); BGSave.Flush();
        }

        // Step 3: fill the growth bar – shown at ~25% progress, completed on evolve
        float growPct = Mathf.Clamp01((player.size - startSize) / Mathf.Max(0.01f, targetSize - startSize));
        if (flow.NeedsShow(3) && growPct > 0.2f && !tutGrowShown)
        {
            tutGrowShown = true;
            if (growBar != null)
                flow.Show(BGHand.Tap(BGShell.I.Hud,
                    () => RectTransformUtility.WorldToScreenPoint(null, growBar.transform.position),
                    BGLoc.T("tut_dar_grow", "Fill bar to evolve!")).CaptionOnly());
        }

        if (flow.Is(3) && flow.Hand)
        {
            flow.Hand.SetCaptionViewport(.5f, .22f);
            if (flow.Hand.Age > 4f || player.size >= targetSize) flow.HideHand();
        }

        // Hide hand on pause
        if (BGShell.I.Current == BGShell.State.Paused && flow.Showing) flow.HideHand();
    }

    Transform NearestFood()
    {
        Transform best = null; float bd = 1e9f;
        foreach (var f in food)
        {
            if (!f.gameObject.activeSelf) continue;
            float d = (f.position - player.t.position).magnitude;
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }

    B NearestPrey()
    {
        B best = null; float bd = 1e9f;
        foreach (var n in npcs)
        {
            if (!n.alive) continue;
            if (!(player.size > n.size * EatRatio(true))) continue;
            if (!TutorialTargetVisible(n.t.position)) continue;
            float d = (n.t.position - player.t.position).magnitude;
            if (d < bd) { bd = d; best = n; }
        }
        return best;
    }

    B NearestPredator()
    {
        B best = null; float bd = 1e9f;
        foreach (var n in npcs)
        {
            if (!n.alive) continue;
            if (!(n.size > player.size * EatRatio(false))) continue;
            if (!TutorialTargetVisible(n.t.position)) continue;
            float d = (n.t.position - player.t.position).magnitude;
            if (d < 8f && d < bd) { bd = d; best = n; }
        }
        return best;
    }
    bool TutorialTargetVisible(Vector3 world)
    {
        var v = cam.WorldToViewportPoint(world);
        return v.z > 0 && v.x > .15f && v.x < .85f && v.y > .18f && v.y < .85f;
    }

    float EatRatio(bool playerEats) => SpermvilleEcologyPlan.EatRatio(playerEats, playerEats ? Lv("mouth") : 0);
    bool CanSwallow(B eater, B meal) => eater.alive && meal.alive && eater.swallowedBy == null && meal.swallowedBy == null
        && eater.engulfMeal == null && meal.engulfMeal == null && eater.size > meal.size * EatRatio(eater == player);
    // Microscope magnification resets every evolution. Bound the within-stage drag too,
    // including food-web giants, so extended play never produces nearly stationary blobs.
    float GrowthViewHeight => camH * Mathf.Pow(Mathf.Max(.6f, player.size), .72f);
    static float BaseSpeed(float s) => SpermvilleEcologyPlan.BaseSpeed(s);
    void Move(B b, float dt)
    {
        b.t.position += b.vel * dt;
        if (playing && !choosing && BGShell.I.Current == BGShell.State.Playing)
            b.t.position += CurrentAt(b.t.position) * dt * (b == player ? 1f / (1f + .3f * Lv("flagella")) : .8f);
        if (b.vel.sqrMagnitude > 0.01f) b.t.rotation = Quaternion.Slerp(b.t.rotation, Quaternion.LookRotation(b.vel.normalized), 1f - Mathf.Exp(-dt * 12f));
        b.t.localScale = Vector3.Lerp(b.t.localScale, Vector3.one * b.size, dt * 6f);
    }
    void Grow(B b, float area) { b.size = Mathf.Sqrt(b.size * b.size + area); }
    void Swallow(B eater, B meal)
    {
        if (!CanSwallow(eater, meal)) return;
        meal.alive = false; meal.swallowedBy = eater; eater.engulfMeal = meal;
        meal.biteStart = eater.t.InverseTransformPoint(meal.t.position);
        meal.biteSize = meal.t.localScale.x; meal.biteAge = 0;
        meal.visual.State(Vector3.zero, meal.biteSize, meal == player ? Color.white : RelativeColor(meal.size / player.size));
        eater.visual.Swallow();
    }
    // A cyst hatches a small forager. It brings actual nutrients within reach,
    // leaving ingestion, growth, missions and the bloom objective on the normal path.
    DarwinBlobVisual hatchling;
    int forageIndex = -1, hatchStage;
    float forageRest, hatchHint;
    bool returning;
    void RetireHatchling()
    {
        if (hatchling) hatchling.gameObject.SetActive(false);
        forageIndex = -1; hatchStage = 0; hatchHint = 0; returning = false;
    }
    void Hatch()
    {
        if (!hatchling)
        {
            var root = new GameObject("Cyst hatchling").transform;
            root.SetParent(transform,false);
            var body = new GameObject("PlayerMesh",typeof(MeshFilter),typeof(MeshRenderer));
            body.transform.SetParent(root,false);
            hatchling = DarwinBlobVisual.Attach(root,495);
        }
        if (hatchStage == 0)
        {
            hatchling.transform.position = player.t.position;
            hatchling.transform.localScale = Vector3.one * .12f;
            hatchling.gameObject.SetActive(true);
            hatchling.ResetMotion(); forageRest = .8f; hatchHint = 4f;
        }
        hatchStage = Mathf.Min(3,hatchStage+1);
        hatchling.Swallow(.7f);
    }
    void SwimHatchling(float dt)
    {
        var pet = hatchling.transform;
        var origin = player.t.position;
        float reach = (2.5f + .55f*hatchStage)*player.size;
        float size = (.32f + .055f*hatchStage)*player.size;
        pet.localScale = Vector3.Lerp(pet.localScale,Vector3.one*size,1-Mathf.Exp(-dt*5));
        forageRest -= dt; hatchHint = Mathf.Max(0, hatchHint - dt);
        if (forageIndex < 0 && forageRest <= 0)
        {
            float best = reach*reach;
            for (int i=0;i<CystIndex;i++)
            {
                if (!food[i].gameObject.activeSelf) continue;
                float d = (origin-food[i].position).sqrMagnitude;
                if (d < best && d > player.size*player.size) { best=d; forageIndex=i; }
            }
            returning = false; forageRest = .32f;
        }
        if (forageIndex >= 0)
        {
            var target = food[forageIndex];
            // A nutrient already eaten, recycled, or swept away belongs to the world again.
            if (!target.gameObject.activeSelf || (origin-target.position).sqrMagnitude > reach*reach ||
                (returning && (target.position-pet.position).sqrMagnitude > size*size))
            { forageIndex = -1; forageRest = returning ? 2f : .25f; }
            else if (!returning && (target.position-pet.position).sqrMagnitude < size*size*.6f)
            { returning = true; hatchling.Swallow(.4f); }
        }
        Vector3 escort = origin + (player.t.right * (1.1f+.24f*Mathf.Sin(genAge*2)) - player.t.forward*.6f)*player.size;
        var goal = forageIndex < 0 ? escort : returning ? origin : food[forageIndex].position;
        var delta = goal-pet.position;
        float speed = BaseSpeed(player.size)*1.6f + Mathf.Max(0,delta.magnitude-reach)*4;
        var velocity = Vector3.ClampMagnitude(delta*9,speed);
        pet.position += velocity*dt;
        if (velocity.sqrMagnitude > .02f) pet.rotation = Quaternion.Slerp(pet.rotation,Quaternion.LookRotation(velocity),1-Mathf.Exp(-dt*13));
        if (returning && forageIndex >= 0)
        {
            food[forageIndex].position = pet.position + delta.normalized*size*.6f;
            if ((pet.position-origin).sqrMagnitude < player.size*player.size*.5f)
            { forageIndex = -1; forageRest = 2.5f; }
        }
        hatchling.LookAt(goal);
        hatchling.State(velocity,size,Color.Lerp(new Color(1,.65f,.08f),new Color(.2f,1,.85f),(hatchStage-1)*.5f));
    }

    void UpdateSwallow(B meal, float dt)
    {
        meal.biteAge += dt;
        float k = Mathf.Clamp01(meal.biteAge / SwallowSeconds);
        var eater = meal.swallowedBy;
        if (eater == null) return;
        // First the membrane reaches around the intact prey; then the enclosed prey
        // moves into the body and dissolves. No face opening or detached effect.
        float absorb = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, 1f, k));
        meal.t.position = eater.t.TransformPoint(meal.biteStart * (1f - absorb * .9f));
        meal.t.localScale = Vector3.one * meal.biteSize * (1f - absorb);
        eater.visual.Engulf(meal.t.position, meal.biteSize * (1f - absorb), Mathf.Sin(Mathf.Min(1f, k / .42f) * Mathf.PI * .5f) * (1f - absorb));
        if (k >= 1f)
        {
            eater.visual.Engulf(eater.t.position, 0, 0);
            eater.engulfMeal = null; meal.swallowedBy = null;
            if (meal == player) meal.t.gameObject.SetActive(false);
            else Respawn(meal, false);
        }
    }
    void Interact(B n, float d)
    {
        float touch = SpermvilleEcologyPlan.ContactRadius(player.size, n.size);
        if (!playing || !player.alive || !n.alive || d > touch + .025f || SettlingEvolution) return;
        if (CanSwallow(player, n))
        {
            Grow(player, SpermvilleEcologyPlan.PreyArea(n.size, gen, Lv("metab"))); eaten++;
            if (seededEcology == null)
            {
                BGRun.Add("blobs_eaten"); BGRun.Score += Mathf.RoundToInt(100 * n.size * Mathf.Sqrt(lineageScale));
                if (eaten % 3 == 0) BGRun.Coins++;
            }
            if (n.species == 1) shoalMeals++;
            if (n.formidable) evadedLunges++;
            BGAudio.Synth("squish", 0.6f, 1.2f / Mathf.Sqrt(n.size)); BGHaptics.Medium(); BGJuice.Shake(0.1f);
            Swallow(player, n);
        }
        else if (CanSwallow(n, player))
        {
            if (graceT > 0 || LearningFirstGeneration)
            {
                // A new player gets one brief learning window to perform the real escape
                // and mutation actions. Completed onboarding never receives this grace.
                var away = (n.t.position - player.t.position).normalized;
                n.vel = away * 4f; n.wander = n.desired = away;
                n.huntState = 3; n.stateT = 1.5f; return;
            }
            if (spikesLeft > 0) { spikesLeft--; n.size *= 0.7f; graceT = 1.3f; BGAudio.Synth("bonk", 0.8f); BGHaptics.Heavy(); BGJuice.Shake(0.3f); player.vel = -(n.t.position - player.t.position).normalized * 8f; BGOverlay.I.Float(player.t.position, BGLoc.T("spiked", "SPIKED!"), BGUI.Accent2, 70, cam); return; }
            // The predator visibly engulfs the player before the continue screen appears.
            Grow(n, SpermvilleEcologyPlan.PreyArea(player.size, gen, 0));
            Swallow(n, player); Die("eaten");
        }
    }
    void NpcVsNpc()
    {
        for (int i = 0; i < npcs.Count; i++)
            for (int j = i + 1; j < npcs.Count; j++)
            {
                var a = npcs[i]; var b = npcs[j]; if (!a.alive || !b.alive) continue;
                float touch = SpermvilleEcologyPlan.ContactRadius(a.size, b.size);
                if ((a.t.position - b.t.position).sqrMagnitude > (touch + .025f) * (touch + .025f)) continue;
                FeedNpcPair(a, b);
            }
    }

    void FeedNpcPair(B a, B b)
    {
        if (SettlingEvolution) return;
        if (CanSwallow(a, b)) { Grow(a, SpermvilleEcologyPlan.PreyArea(b.size, gen, 0)); Swallow(a, b); }
        else if (CanSwallow(b, a)) { Grow(b, SpermvilleEcologyPlan.PreyArea(a.size, gen, 0)); Swallow(b, a); }
    }

    // All actors use this water-plane solver: deterministic, allocation-free and
    // independent of disabled legacy rigidbodies. Only an active meal bypasses it.
    void SolveContacts()
    {
        for (int pass = 0; pass < 4; pass++)
        {
            for (int i = 0; i < npcs.Count; i++)
            {
                var a = npcs[i];
                if (!a.alive || !a.t.gameObject.activeSelf) continue;
                if (player.alive) Separate(player, a, pass == 0);
                for (int j = i + 1; j < npcs.Count; j++)
                    if (npcs[j].alive && npcs[j].t.gameObject.activeSelf) Separate(a, npcs[j], pass == 0);
            }
        }
    }
    void Separate(B a, B b, bool animate)
    {
        if (!a.alive || !b.alive) return;
        Vector3 delta = b.t.position - a.t.position; delta.y = 0;
        float radius = SpermvilleEcologyPlan.ContactRadius(a.t.localScale.x, b.t.localScale.x);
        float d2 = delta.sqrMagnitude;
        if (animate && d2 <= (radius + .025f) * (radius + .025f))
        {
            if (a == player) Interact(b, Mathf.Sqrt(d2));
            else if (b == player) Interact(a, Mathf.Sqrt(d2));
            else if (!dying) FeedNpcPair(a, b);
            if (!a.alive || !b.alive) return;
        }
        if (d2 >= radius * radius) return;
        float d = Mathf.Sqrt(d2);
        Vector3 normal = d > .0001f ? delta / d : ((a.id & 1) == 0 ? Vector3.right : Vector3.forward);
        float massA = Mathf.Max(.01f, a.size * a.size), massB = Mathf.Max(.01f, b.size * b.size);
        float shareA = massB / (massA + massB), shareB = 1 - shareA;
        Vector3 correction = normal * (radius - d + .001f);
        a.t.position -= correction * shareA; b.t.position += correction * shareB;
        float closing = Vector3.Dot(a.vel - b.vel, normal);
        if (closing > 0)
        {
            Vector3 impulse = normal * closing * 1.12f;
            a.vel -= impulse * shareA; b.vel += impulse * shareB;
        }
        if (animate)
        {
            float force = Mathf.Clamp01((radius - d) / Mathf.Max(.1f, radius) * 4f + closing * .025f);
            a.visual.Contact(normal, force); b.visual.Contact(-normal, force);
        }
    }
    void Die(string why)
    {
        if (!playing || dying) return;
        // Log gen1 eaten count for difficulty tracking
        if (gen == 1) { gen1EatenAtEnd = eaten; Debug.Log("BG_RESULT darwin_gen1_eaten=" + gen1EatenAtEnd); }
        playing = false; player.alive = false;
        if(reef && reef.gameObject.activeSelf)
        {
            reef.Retract();
            if(haloSr)haloSr.color=Color.clear;
        }
        BGAudio.Synth(why == "eaten" ? "squish" : "fail", 1f, 0.7f); BGAudio.Synth("gameover", 0.6f); BGHaptics.Fail(); BGJuice.Shake(0.5f); BGJuice.HitStop(0.12f);
        BGOverlay.Flash(new Color(1, 0.2f, 0.2f, 0.4f));
        BGOverlay.I.Float(player.t.position, why == "eaten" ? BGLoc.T("eaten", "EATEN!") : BGLoc.T("starved", "STARVED!"), BGUI.Danger, 100, cam);
        if (flow != null) flow.HideHand();
        deathReason = why; deathSettle = .16f;
        dying = why == "eaten" && player.swallowedBy != null;
        if(Dive(false)){dying=true;return;}
        if (!dying) FinishDeath();
    }

    void FinishDeath()
    {
        dying = false;
        if (seededEcology != null) EndSeededEcology(deathReason == "eaten" ? SeededEcologyResult.Eaten : SeededEcologyResult.Starved);
        else GameOver(deathReason);
    }

    // ============================================================ EVOLUTION
    void Evolve()
    {
        // One commitment per generation, even with several simultaneous meals or a stale
        // callback. Earned biomass remains on the organism while it completes adaptation.
        if (!EvolutionReady) return;
        evolutionCommitted = choosing = true;
        // Log gen1 eaten count for difficulty tracking
        if (gen == 1) { gen1EatenAtEnd = eaten; Debug.Log("BG_RESULT darwin_gen1_eaten=" + gen1EatenAtEnd); }
        if (seededEcology == null) { BGRun.Score += 200 * gen; BGRun.Coins += 3 + gen; BGRun.Add("evolutions"); }
        BGAudio.Synth("success", 0.9f); BGHaptics.Success(); BGOverlay.Flash(new Color(0.6f, 1f, 0.6f, 0.4f)); BGJuice.Shake(0.2f);
        Time.timeScale = 0;
        var pool = muts.FindAll(m => m.lv < m.max); var pick = new List<Mut>();
        if (pool.Count == 0) { choosing = false; Time.timeScale = 1; AdvanceGeneration(); return; }
        var pickRng = seededEcology?.Stream(SeededVisitIndex, 4, 0) ?? default;
        while (pick.Count < 3 && pool.Count > 0)
        {
            int index = seededEcology == null ? URandom.Range(0, pool.Count) : pickRng.Next(pool.Count);
            var m = pool[index]; pool.RemoveAt(index); pick.Add(m);
        }
        cardLayer = BGUI.Rect(BGShell.I.Root, "Mutations"); BGUI.Stretch(cardLayer);
        var dim = cardLayer.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0.05f, 0.03f, 0.72f);
        var t = BGUI.Label(cardLayer, BGLoc.T("evolve", "EVOLUTION!"), 110, BGUI.Accent, TextAlignmentOptions.Center, true); BGUI.Place(t.rectTransform, new Vector2(.5f, .5f), new Vector2(1000, 150), new Vector2(0, 520));
        var st = BGUI.Label(cardLayer, BGLoc.T("pick_mutation", "Choose a mutation"), 44, Color.white); BGUI.Place(st.rectTransform, new Vector2(.5f, .5f), new Vector2(900, 70), new Vector2(0, 420));
        if (seededEcology == null || gen < SpermvilleEcologyPlan.Visits)
        {
            int next = seededEcology == null ? gen % 6 : (int)seededEcology[gen].Habitat;
            var forecast = BGUI.Label(cardLayer, BGLoc.T("eco_next", "NEXT") + ": " + HabitatName(next) + "\n" + HabitatHint(next), 30, BGUI.Accent2);
            BGUI.Place(forecast.rectTransform, new Vector2(.5f, .5f), new Vector2(980, 130), new Vector2(0, -410));
        }
        for (int i = 0; i < pick.Count; i++)
        {
            var m = pick[i]; float x = (i - (pick.Count - 1) * 0.5f) * 340f;
            var b = BGUI.Button(cardLayer, "", BGUI.PanelCol, () => Choose(m), new Vector2(310, 560)); var r = (RectTransform)b.transform;
            BGUI.Place(r, new Vector2(.5f, .5f), new Vector2(310, 560), new Vector2(x, -20)); var body = r.Find("Body");
            var ic = BGUI.Img(body, m.icon, BGUI.Accent2); BGUI.Place(ic.rectTransform, new Vector2(.5f, 1), new Vector2(140, 140), new Vector2(0, -50), new Vector2(.5f, 1));
            var n = BGUI.Label(body, BGLoc.T("mut_" + m.id, m.name), 44, Color.white); BGUI.Place(n.rectTransform, new Vector2(.5f, 1), new Vector2(280, 110), new Vector2(0, -192), new Vector2(.5f, 1));
            var d = BGUI.Label(body, BGLoc.T("mutd_" + m.id, m.desc), 34, BGUI.TextDim); BGUI.Place(d.rectTransform, new Vector2(.5f, 1), new Vector2(270, 148), new Vector2(0, -310), new Vector2(.5f, 1));
            n.enableAutoSizing = d.enableAutoSizing = true;
            n.fontSizeMin = 29; n.fontSizeMax = 44; d.fontSizeMin = 24; d.fontSizeMax = 34;
            var lv = BGUI.Label(body, "Lv " + (m.lv + 1) + " / " + m.max, 32, BGUI.Accent); BGUI.Place(lv.rectTransform, new Vector2(.5f, 0), new Vector2(280, 60), new Vector2(0, 30), new Vector2(.5f, 0));
            r.localScale = Vector3.zero; var rr = r; BGTween.Run(0.35f, k => { if (rr) rr.localScale = Vector3.one * k; }, Ease.OutBack, null, 0.1f + i * 0.08f);
        }
        if (flow != null && flow.Is(3)) flow.HideHand();
        int choiceEpoch = worldEpoch; var choiceLayer = cardLayer;
        if (botActive && seededEcology == null) BGTween.Delay(1.5f, () => { if (worldEpoch == choiceEpoch && cardLayer == choiceLayer && choosing && pick.Count > 0) Choose(pick[0]); });
    }
    void Choose(Mut m)
    {
        if (!choosing) return;
        if (flow != null && flow.Is(3)) { flow.Complete(); BGSave.Flush(); }
        m.lv++;
        if (seededEcology == null)
        {
            BGRun.Add("mutations"); BGAnalytics.Log("mutation_pick", "id", m.id, "gen", gen);
        }
        BGAudio.Synth("unlock", 0.8f);
        if (cardLayer) Destroy(cardLayer.gameObject);
        choosing = false; Time.timeScale = 1;
        if(!Dive(true))AdvanceGeneration();
    }
    void AdvanceGeneration()
    {
        int completed = gen;
        if (seededEcology != null && ++seededVisitsCompleted == SpermvilleEcologyPlan.Visits)
        {
            EndSeededEcology(SeededEcologyResult.Complete);
            return;
        }
        StartGen(completed + 1);
        // Three meaningful adaptations precede the hunter habitat in the first cycle.
        // Ordinary seeded runs reached this boundary in roughly 82–108 seconds.
        if (completed % 3 == 0) lineageMilestonePending = true;
    }
    void Dash() { if (dashCd > 0 || Lv("dash") == 0 || !playing) return; dashT = 0.35f; dashCd = 3.5f - 0.8f * Lv("dash"); BGAudio.Synth("whoosh", 0.8f); BGHaptics.Light(); }

    // ============================================================ INPUT + HUD
    void ReadInput(float dt)
    {
        if (botActive) { movementPointer.Clear(); fingerCamera.SetPointer(false, Vector2.zero); inputDir = botDir; return; }
        var k = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
        if (Input.GetKeyDown(KeyCode.Space)) Dash();
        if (k.sqrMagnitude > 0.01f) { movementPointer.Clear(); fingerCamera.SetPointer(false, Vector2.zero); inputDir = k.normalized; return; }
        if (BGShell.I.AnyModal) { movementPointer.Clear(); fingerCamera.SetPointer(false, Vector2.zero); drag = false; inputDir = Vector3.zero; return; }
        movementPointer.Read();
        if (movementPointer.SecondaryBeganCount > 0) Dash();
        var p = movementPointer.Position;
        if (movementPointer.Began)
        {
            origin = p; drag = true;
        }
        fingerCamera.SetPointer(movementPointer.Active && drag, p);
        if (!movementPointer.Active) { drag = false; inputDir = Vector3.Lerp(inputDir, Vector3.zero, dt * 2f); return; }
        if (!drag) return;
        var v = p - origin; float max = Screen.height * 0.07f; if (v.magnitude > max) origin = p - v.normalized * max;
        if (v.magnitude > Screen.height * 0.01f) inputDir = new Vector3(v.x, 0, v.y).normalized * Mathf.Clamp01(v.magnitude / max * 1.4f);
    }
    public override void BuildHud(RectTransform hud)
    {
        genLabel = BGUI.Label(hud, "", 52, BGUI.Accent, TextAlignmentOptions.Center, true, "Gen"); BGUI.Place(genLabel.rectTransform, new Vector2(.5f, 1), new Vector2(620, 90), new Vector2(0, -50), new Vector2(.5f, 1));
        genLabel.textWrappingMode = TextWrappingModes.NoWrap; genLabel.enableAutoSizing = true; genLabel.fontSizeMin = 32; genLabel.fontSizeMax = 52;
        growBar = BGUI.Bar(hud, new Color(0, 0, 0, 0.4f), BGUI.Good, new Vector2(560, 40)); BGUI.Place((RectTransform)growBar.transform.parent, new Vector2(.5f, 1), new Vector2(560, 40), new Vector2(0, -150), new Vector2(.5f, 1));
        sizeLabel = BGUI.Label(growBar.transform.parent, "", 28, Color.white); BGUI.Stretch(sizeLabel.rectTransform);
        timeBar = BGUI.Bar(hud, new Color(0, 0, 0, 0.4f), BGUI.Accent2, new Vector2(560, 18)); BGUI.Place((RectTransform)timeBar.transform.parent, new Vector2(.5f, 1), new Vector2(560, 18), new Vector2(0, -200), new Vector2(.5f, 1));
        habitatLabel = BGUI.Label(hud, "", 32, BGUI.Accent2); BGUI.Place(habitatLabel.rectTransform, new Vector2(.5f, 1), new Vector2(920, 54), new Vector2(0, -235), new Vector2(.5f, 1));
        habitatLabel.enableAutoSizing = true; habitatLabel.fontSizeMin = 23; habitatLabel.fontSizeMax = 32; habitatLabel.raycastTarget = false;
        ecologyLabel = BGUI.Label(hud, "", 26, BGUI.TextDim); BGUI.Place(ecologyLabel.rectTransform, new Vector2(.5f, 1), new Vector2(950, 78), new Vector2(0, -285), new Vector2(.5f, 1));
        ecologyLabel.enableAutoSizing = true; ecologyLabel.fontSizeMin = 20; ecologyLabel.fontSizeMax = 26; ecologyLabel.raycastTarget = false;
        scoreT = BGUI.Label(hud, "0", 64, Color.white, TextAlignmentOptions.Center, true, "Score"); BGUI.Place(scoreT.rectTransform, new Vector2(.5f, 0), new Vector2(600, 100), new Vector2(0, 60), new Vector2(.5f, 0));
        var cp = BGUI.Panel(hud, new Color(0, 0, 0, 0.3f), false, "Coins"); BGUI.Place(cp.rectTransform, new Vector2(1, 1), new Vector2(200, 86), new Vector2(-40, -56), new Vector2(1, 1));
        var ci = BGUI.Img(cp.transform, "star", BGUI.Accent); BGUI.Place(ci.rectTransform, new Vector2(0, .5f), new Vector2(52, 52), new Vector2(16, 0), new Vector2(0, .5f));
        coinsT = BGUI.Label(cp.transform, "0", 42, Color.white, TextAlignmentOptions.Right); BGUI.Stretch(coinsT.rectTransform, 74, 0, 20, 0);
        dashBtn = BGUI.IconButton(hud, "bolt", BGUI.Accent2, () => Dash(), 180); BGUI.Place((RectTransform)dashBtn.transform, new Vector2(1, 0), new Vector2(180, 180), new Vector2(-60, 160), new Vector2(1, 0));
        dashBtn.gameObject.SetActive(false);
        var dashText = BGUI.Label(dashBtn.transform, BGLoc.T("eco_dash", "DASH"), 27, Color.white);
        BGUI.Place(dashText.rectTransform, new Vector2(.5f, 0), new Vector2(170, 45), new Vector2(0, -15)); dashText.raycastTarget = false;
    }
    void UpdateHud()
    {
        if (!genLabel) return;
        string gt = BGLoc.F("gen_n", "GENERATION {0}", gen); if (cachedGenText != gt) { cachedGenText = gt; genLabel.text = gt; }
        growBar.fillAmount = Mathf.Clamp01((player.size - startSize) / Mathf.Max(0.01f, targetSize - startSize));
        sizeLabel.text = player.size >= targetSize && (!ObjectiveReady || genAge < MinimumStageSeconds)
            ? (genAge < MinimumStageSeconds ? BGLoc.F("eco_adapt_timer", "ADAPT · {0}s", Mathf.CeilToInt(MinimumStageSeconds - genAge)) : BGLoc.T("eco_finish_goal", "FINISH GOAL")) : BGLoc.T("evolve_bar", "EVOLVE");
        timeBar.fillAmount = genT / genLen; timeBar.color = genT < 10 ? BGUI.Danger : BGUI.Accent2;
        if (cachedScore != BGRun.Score) { cachedScore = BGRun.Score; scoreT.text = BGUI.Num(cachedScore); }
        if (cachedCoins != BGRun.Coins) { cachedCoins = BGRun.Coins; coinsT.text = cachedCoins.ToString(); }
        if (habitatLabel) habitatLabel.text = HabitatName(habitat);
        if (ecologyLabel)
        {
            string goal = genAge < 4f ? HabitatHint(habitat) : ObjectiveText();
            if (hatchHint > 0) goal += "\n" + BGLoc.T("hatchling_fetch", "Your hatchling brings you nearby food.");
            else if (returning && forageIndex >= 0) goal += "\n" + BGLoc.T("hatchling_return", "Hatchling bringing food");
            ecologyLabel.text = goal;
        }
        if (dashBtn) dashBtn.interactable = dashCd <= 0 && !choosing;
    }

    // ============================================================ BOT
    // Bot drives tutorial steps correctly, waits for hand.Age > 1.2f before acting
    bool botActive; Vector3 botDir; string motionMode;
    public override void BotTick()
    {
        botActive = true;
        if (motionMode == "swallow" || motionMode == "swim") { botDir = Vector3.forward; return; }
        Vector3 pp = player.t.position, best = Vector3.zero; float bd = 1e9f; Vector3 flee = Vector3.zero;
        bool tutWaiting = flow != null && flow.Showing && flow.Hand != null && flow.Hand.Age < 1.2f;
        // Don't act until the hand has been visible long enough for the autotest screenshot
        if (!tutWaiting)
        {
            foreach (var n in npcs)
            {
                if (!n.alive) continue; var to = n.t.position - pp; float d = to.magnitude;
                float dangerRange = flow != null && flow.Is(2) && flow.Showing ? 10f : 5.5f * Mathf.Sqrt(player.size);
                if (n.size > player.size * EatRatio(false) && d < dangerRange) flee -= to.normalized / Mathf.Max(.5f, d);
                else if (player.size > n.size * EatRatio(true) && d < bd && d < ViewRadius * 1.1f) { bd = d; best = to + n.vel * .16f; }
            }
            // Chase the readable green targets. Nutrients supplement the hunt instead of
            // distracting the bot into grazing through a generation without eating blobs.
            if (best == Vector3.zero)
                foreach (var f in food) { var to = f.position - pp; if (to.magnitude < bd) { bd = to.magnitude; best = to; } }
        }
        var want = flee.sqrMagnitude > 0.01f ? flee.normalized : best.normalized; want.y = 0; botDir = want.normalized;
        if (!tutWaiting && !ObjectiveReady)
        {
            if ((habitat == 1 || habitat == 5) && DiagnosticBloomTarget)
                best = DiagnosticBloomTarget.position - pp;
            else if (habitat == 1)
            {
                var f = NearestFood(); if (f) best = f.position - pp;
            }
            else if (habitat == 2) best = currentDir + Vector3.Cross(Vector3.up, currentDir) * .65f;
            else if (habitat == 3)
            {
                B hunter = null; float distance = float.MaxValue;
                foreach (var n in npcs)
                    if (n.alive && n.size > player.size * 1.15f && (n.species == 3 || n.species == 4))
                    {
                        float d = (n.t.position - pp).sqrMagnitude;
                        if (d < distance) { distance = d; hunter = n; }
                    }
                if (hunter != null)
                {
                    if (hunter.huntState == 1 || hunter.huntState == 2)
                        botDir = Vector3.Cross(Vector3.up, hunter.strikeDir).normalized;
                    else botDir = distance > 12f ? (hunter.t.position - pp).normalized : Vector3.zero;
                    return;
                }
            }
            else if (habitat == 4)
            {
                float distance = float.MaxValue;
                foreach (var n in npcs) if (n.alive && n.species == 1 && player.size > n.size * EatRatio(true))
                {
                    float d = (n.t.position - pp).sqrMagnitude;
                    if (d < distance) { distance = d; best = n.t.position - pp; }
                }
            }
            botDir = (best.normalized + flee * 2f).normalized;
        }
    }
    public override void BotForceEnd() { if (playing) Die("eaten"); }

    // ============================================================ PREVIEW SEED (for winrun -bgseeds)
    public override void PreviewSeed(string tag, int seed)
    {
        if (tag == "gen" || tag == "")
        {
            // Show background for generation seed
            worldSeed = 7341;
            if (microcosm) { microcosm.SetHabitat(worldSeed, seed + 1, seed % 6, true); microcosm.Tick(0); }
        }
    }

    public override float StageMotion(string tag)
    {
        if (tag == "ecology")
        {
            int seed; if (!int.TryParse(BG.ArgValue("-darwinseed", "731"), out seed)) seed = 731;
            URandom.InitState(seed); StartRun();
            Debug.Log("BG_RESULT darwin_ecology_seed=" + seed);
            return 70f;
        }
        if (tag == "swallow" || tag == "swim")
        {
            motionMode = tag; if (flow != null) flow.HideHand();
            player.t.position = new Vector3(0, player.t.position.y, 0); player.t.rotation = Quaternion.identity;
            player.vel = Vector3.zero; player.visual.ResetMotion(); botActive = true; botDir = Vector3.forward;
            foreach (var n in npcs) { n.t.position += Vector3.right * 100f; n.alive = false; }
            foreach (var f in food) f.position += Vector3.right * 100f;
            if (tag == "swallow" && npcs.Count > 0)
            {
                var n = npcs[0]; n.alive = true; n.size = .57f; n.t.localScale = Vector3.one * n.size;
                n.t.position = player.t.position + Vector3.forward * 1.25f; n.vel = n.wander = Vector3.forward;
                n.visual.ResetMotion();
            }
            return 0;
        }
        return 0;
    }
}
