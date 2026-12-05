#if UNITY_STANDALONE_WIN && DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BatGizmo;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Opt-in actual-player camera proof, with disposable synthetic pointer frames.
/// The ordinary input adapter and camera run unchanged; native touch feel still
/// requires a physical phone. The normal autoplay driver is explicitly excluded.
public sealed class FeelCameraReview : MonoBehaviour
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    [Serializable] sealed class Sample
    {
        public string phase, npcPhase;
        public float realtime, x, y, depth, cameraX, cameraY, cameraZ, pointerX, pointerY, lag, acceleration, approach, orbit;
        public float geometryLeft, geometryRight, geometryBottom, geometryTop, fittedDepth, minimumDepth;
        public int geometryPoints;
        public float shakeOffset, shakeRoll;
        public bool pointerOwned, guard;
    }
    [Serializable] sealed class Report
    {
        public string game, buildGuid, version, setup = "Actual Windows development player; isolated saves; synthetic owning-pointer frames through production input adapter. Spermville hazards/food withheld only in this camera fixture.";
        public string oracleContractVersion = "paired-native-skin-world-v1";
        public string renderContractVersion = "same-frame-rendered-camera-v1";
        public string diagnosticContractVersion = "same-frame-camera-identity-v1";
        public bool diagnosticOnly, productAccepted;
        public string identityFinding;
        public bool expectedAssociationFound, actualCameraCropObserved;
        public int gameCameraId, authoredCameraId, helperCameraId;
        public List<CameraIdentity> cameraInventory = new List<CameraIdentity>();
        public List<FollowIdentity> legacyFollows = new List<FollowIdentity>();
        public List<RenderIdentity> renderFrames = new List<RenderIdentity>();
        public List<CaptureIdentity> captureFrames = new List<CaptureIdentity>();
        public List<int> activeRenderFrames = new List<int>(), completedPlayerFrames = new List<int>();
        public int strictRenderVertexChecks, strictSkinRenderPoses, strictSkinRenderVertexChecks, strictFlagellumRenderPoses, renderAssociationChecks, renderCaptureChecks, renderFailures;
        public bool complete;
        public int checks, failures, motionFrames, visibleApproachFrames, visibleLoopFrames, visibleExitFrames;
        public int renderedVertexChecks, renderedGeometryFrames, directionReversals, wingPoseSamples, flagellumSamples;
        public int maximumTraumaFrames, restartReadabilityChecks, growthRestartChecks;
        public List<SkinEvidence> skins = new List<SkinEvidence>();
        public List<string> results = new List<string>(), errors = new List<string>(), screenshots = new List<string>();
        public List<Sample> samples = new List<Sample>();
    }
    [Serializable] sealed class CameraIdentity
    {
        public int id, parentCamera, mask, display;
        public string name, hierarchy, tag, role, cameraType, clearFlags;
        public bool enabled, active, selectedGameCamera, authoredCamera, helperCamera, targetTexture, orthographic;
        public float fov, aspect, nearClip, farClip, depth, orthographicSize;
        public Rect rect, pixelRect;
        public Vector3 localPosition, worldPosition, localScale, lossyScale;
        public Quaternion localRotation, worldRotation;
        public float[] view, projection, worldMatrix, cullingMatrix;
        public List<int> stack = new List<int>();
    }
    [Serializable] sealed class FollowIdentity
    {
        public int id, cameraId;
        public string type, hierarchy;
        public bool enabled, active;
    }
    [Serializable] sealed class RendererIdentity
    {
        public int id, layer, vertices;
        public string hierarchy, type, vertexSpace;
        public bool unityIsVisible;
        public List<string> materials = new List<string>();
        public float left, right, bottom, top, minimumDepth;
        public bool cropped, rendererBoundsContainVertices = true, currentMeshBoundsContainVertices = true;
        public Rect rendererBoundsProjection, currentMeshBoundsProjection;
        public Rect selectedViewProjection, authoredViewProjection;
        public Rect secondarySkinProjection, twoBoneSkinProjection;
        public int checkedSkinStreams;
    }
    [Serializable] sealed class RenderIdentity
    {
        public int frame;
        public float realtime;
        public string phase;
        public bool completed;
        public CameraIdentity camera;
        public Vector3 headViewport;
        public Rect cachedHelperEnvelopeProjection;
        public List<RendererIdentity> renderers = new List<RendererIdentity>();
    }
    [Serializable] sealed class CaptureIdentity
    {
        public string file;
        public int frame, width, height;
        public List<int> renderedCameraIds = new List<int>();
    }
    [Serializable] sealed class SkinEvidence
    {
        public string renderer, mesh;
        public int vertices, weights, bones, bindposes, blendShapes, quality, gpuQuality;
        public Vector3 localScale, lossyScale;
        public float maximumWeightSumError;
        public List<float> falseTrs = new List<float> { 0, 0, 0 }, falseTr = new List<float> { 0, 0, 0 },
            trueTrs = new List<float> { 0, 0, 0 }, trueTr = new List<float> { 0, 0, 0 };
        public string primaryOracle = "BakeMesh(true)+TransformPoint", secondaryOracle = "BakeMesh(false)+TR-only";
        public int sampledPoses, worldVerticesChecked, nonUnitScalePoses;
        public float maximumPairedWorldResidual, maximumPrimaryTwoBoneResidual, maximumSecondaryTwoBoneResidual;
        public Vector3 minimumLocalScale, maximumLocalScale, minimumLossyScale, maximumLossyScale;
    }
    readonly Report report = new Report();
    MovementPointer.Frame input;
    BGGame game;
    FingerAwareFollow follow;
    Camera view;
    string output;
    bool finished, dragon;
    readonly List<Renderer> geometry = new List<Renderer>();
    readonly Dictionary<SkinnedMeshRenderer, Mesh> baked = new Dictionary<SkinnedMeshRenderer, Mesh>();
    readonly List<Vector3> vertices = new List<Vector3>();
    MeshFilter membrane;
    Renderer membraneRenderer;
    MaterialPropertyBlock membraneProperties;
    Vector3[] membraneVertices, membraneNormals;
    int geometryFrame;
    bool identityProbe, identityCapturing, strictRendering;
    string identityPhase;
    Camera authoredCamera;
    Exception identityError;
    int lastExpectedFrame = -1;
    readonly Dictionary<int, HashSet<int>> expectedRenderers = new Dictionary<int, HashSet<int>>();
    readonly Dictionary<int, List<RenderIdentity>> frameRenders = new Dictionary<int, List<RenderIdentity>>();
    readonly HashSet<int> verifiedFrames = new HashSet<int>();
    readonly Dictionary<SkinnedMeshRenderer, SkinSource> skinSources = new Dictionary<SkinnedMeshRenderer, SkinSource>();
    readonly Dictionary<SkinnedMeshRenderer, Mesh> secondaryBaked = new Dictionary<SkinnedMeshRenderer, Mesh>();
    sealed class SkinSource
    {
        public Mesh mesh;
        public Vector3[] positions, primaryWorld, secondaryWorld, twoBoneWorld;
        public BoneWeight[] weights;
        public Matrix4x4[] bind;
        public Transform[] bones;
        public SkinEvidence evidence;
    }
    static double Now => Time.realtimeSinceStartupAsDouble;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (!BG.HasArg("-bgFeelReview")) return;
        BGAutoTest.Started = true; BGTutorial.SkipAll = true;
        if (!BG.HasArg("-bgautotest") || string.IsNullOrEmpty(BG.ArgValue("-bgFeelReview", ""))) { Application.Quit(2); return; }
        var host = new GameObject("[Camera feel review]"); DontDestroyOnLoad(host); host.AddComponent<FeelCameraReview>();
    }
    static object Get(object owner, string field) => owner.GetType().GetField(field, Fields).GetValue(owner);
    static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Fields).SetValue(owner, value);
    static object Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Fields).Invoke(owner, args);
    void Start()
    {
        Application.runInBackground = true;
        output = BG.ArgValue("-bgFeelReview", ""); Directory.CreateDirectory(output);
        MovementPointer.ReviewFrame = () => input;
        identityProbe = BG.HasArg("-bgCameraIdentityProbe"); report.diagnosticOnly = identityProbe;
        if (identityProbe) report.setup += " Diagnostic camera identity only; observed cropping is retained and never represents product acceptance.";
        Application.logMessageReceived += Observe;
        StartCoroutine(Drive(Run()));
    }
    void Observe(string message, string trace, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message);
    }
    IEnumerator Drive(IEnumerator steps)
    {
        var stack = new Stack<IEnumerator>(); stack.Push(steps);
        while (stack.Count != 0)
        {
            object step;
            try { if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } step = stack.Peek().Current; }
            catch (Exception error) { report.failures++; report.errors.Add(error.ToString()); break; }
            if (step is IEnumerator nested) stack.Push(nested); else yield return step;
        }
        MovementPointer.ReviewFrame = null;
        if (strictRendering)
        {
            try
            {
                if (lastExpectedFrame >= 0) VerifyRenderFrame(lastExpectedFrame);
                CheckRenderError();
                Require(report.activeRenderFrames.Count >= 90 && report.completedPlayerFrames.Count == report.activeRenderFrames.Count &&
                    report.renderAssociationChecks >= report.completedPlayerFrames.Count && report.strictRenderVertexChecks > 10000 &&
                    report.renderCaptureChecks == report.screenshots.Count && report.renderFailures == 0,
                    "every active gameplay render and synchronous capture has complete actual camera/layer geometry proof");
            }
            catch (Exception error) { report.failures++; report.errors.Add(error.ToString()); }
        }
        RenderPipelineManager.beginCameraRendering -= IdentityRender;
        RenderPipelineManager.endCameraRendering -= IdentityRenderCompleted;
        Application.logMessageReceived -= Observe;
        report.checks++; if (report.errors.Count > 0) report.failures++;
        foreach (var mesh in baked.Values) if (mesh) Destroy(mesh);
        foreach (var mesh in secondaryBaked.Values) if (mesh) Destroy(mesh);
        report.complete = finished && report.failures == 0;
        report.productAccepted = report.complete && !identityProbe;
        File.WriteAllText(Path.Combine(output, "feel-review.json"), JsonUtility.ToJson(report, true));
        Debug.Log("BG_RESULT feel_camera " + report.game + " checks=" + report.checks + " failures=" + report.failures);
        Application.Quit(report.complete ? 0 : 1);
    }
    void Require(bool expected, string message)
    {
        report.checks++;
        if (!expected) throw new InvalidOperationException(message);
        report.results.Add("PASS " + message);
    }
    IEnumerator Until(Func<bool> ready, string condition, float timeout = 15)
    {
        double end = Now + timeout;
        while (!ready() && Now < end) yield return null;
        Require(ready(), condition);
    }
    MovementPointer.Contact Contact(int id, Vector2 at, TouchPhase phase, bool ui = false) =>
        new MovementPointer.Contact { id = id, position = new Vector2(at.x * Screen.width, at.y * Screen.height), phase = phase, overUi = ui };
    void Touch(int id, Vector2 at, TouchPhase phase, bool ui = false) => input = new MovementPointer.Frame { contacts = new[] { Contact(id, at, phase, ui) } };
    IEnumerator Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            yield return new WaitForEndOfFrame();
            CheckRenderError(); if (strictRendering) VerifyRenderFrame(Time.frameCount);
        }
    }
    IEnumerator Shot(string name)
    {
        yield return IdentityShot(name);
    }
    static string Hierarchy(Transform node)
    {
        string path = node.name;
        while (node.parent) { node = node.parent; path = node.name + "/" + path; }
        return path;
    }
    static float[] MatrixValues(Matrix4x4 matrix)
    {
        var values = new float[16]; for (int i = 0; i < 16; i++) values[i] = matrix[i]; return values;
    }
    CameraIdentity Identify(Camera camera)
    {
        var data = camera.GetComponent<UniversalAdditionalCameraData>();
        var row = new CameraIdentity { id = camera.GetInstanceID(), name = camera.name, hierarchy = Hierarchy(camera.transform), tag = camera.tag,
            enabled = camera.enabled, active = camera.gameObject.activeInHierarchy, mask = camera.cullingMask, display = camera.targetDisplay,
            targetTexture = camera.targetTexture, fov = camera.fieldOfView, aspect = camera.aspect, rect = camera.rect, pixelRect = camera.pixelRect,
            nearClip = camera.nearClipPlane, farClip = camera.farClipPlane, depth = camera.depth, cameraType = camera.cameraType.ToString(),
            clearFlags = camera.clearFlags.ToString(), orthographic = camera.orthographic, orthographicSize = camera.orthographicSize,
            localPosition = camera.transform.localPosition, localRotation = camera.transform.localRotation, localScale = camera.transform.localScale,
            worldPosition = camera.transform.position, worldRotation = camera.transform.rotation, lossyScale = camera.transform.lossyScale,
            view = MatrixValues(camera.worldToCameraMatrix), projection = MatrixValues(camera.projectionMatrix), worldMatrix = MatrixValues(camera.transform.localToWorldMatrix),
            cullingMatrix = MatrixValues(camera.cullingMatrix),
            selectedGameCamera = camera == view, authoredCamera = camera == authoredCamera, helperCamera = camera.GetComponent<FingerAwareFollow>() == follow,
            role = data ? data.renderType.ToString() : "no-URP-data" };
        var ancestor = camera.transform.parent;
        while (ancestor) { var owner = ancestor.GetComponent<Camera>(); if (owner) { row.parentCamera = owner.GetInstanceID(); break; } ancestor = ancestor.parent; }
        if (data && data.renderType == CameraRenderType.Base && data.cameraStack != null)
            foreach (var overlay in data.cameraStack) if (overlay) row.stack.Add(overlay.GetInstanceID());
        return row;
    }
    void InventoryIntegration()
    {
        report.gameCameraId = view.GetInstanceID(); report.helperCameraId = follow.GetComponent<Camera>().GetInstanceID();
        if (dragon) authoredCamera = (Camera)Get(Get(game, "dragon"), "camera");
        report.authoredCameraId = authoredCamera ? authoredCamera.GetInstanceID() : 0;
        foreach (var camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (camera.enabled && camera.gameObject.activeInHierarchy) report.cameraInventory.Add(Identify(camera));
        foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (behaviour.GetType().Name == "CameraFollowDragon" || behaviour.GetType().Name == "CameraFollow")
            {
                var camera = behaviour.GetComponent<Camera>();
                report.legacyFollows.Add(new FollowIdentity { id = behaviour.GetInstanceID(), type = behaviour.GetType().Name,
                    hierarchy = Hierarchy(behaviour.transform), cameraId = camera ? camera.GetInstanceID() : 0,
                    enabled = behaviour.enabled, active = behaviour.gameObject.activeInHierarchy });
            }
        if (!dragon)
        {
            foreach (var renderer in follow.Target.GetComponentsInChildren<Renderer>(true))
                if ((renderer is MeshRenderer || renderer is SkinnedMeshRenderer) && !geometry.Contains(renderer)) geometry.Add(renderer);
        }
    }
    void BeginProductGuard()
    {
        InventoryIntegration();
        if (dragon)
        {
            Require(view == authoredCamera && view.GetComponent<UniversalAdditionalCameraData>().renderType == CameraRenderType.Base,
                "actual game helper and shake own the original authored Base camera");
            var oldFollow = view.GetComponent("CameraFollowDragon") as Behaviour;
            Require(oldFollow && !oldFollow.enabled, "the authored Base's original legacy follow is disabled");
            var stack = view.GetComponent<UniversalAdditionalCameraData>().cameraStack;
            Require(stack != null && stack.Count == 1 && stack[0] && stack[0].transform.parent == view.transform &&
                view.cullingMask == 55 && stack[0].cullingMask == 128 && view.CompareTag("MainCamera") && stack[0].CompareTag("MainCamera"),
                "original Base Overlay hierarchy stack tags and layer masks remain intact");
        }
        else
        {
            Require(report.cameraInventory.Count == 1 && report.cameraInventory[0].id == view.GetInstanceID() &&
                report.cameraInventory[0].role == "Base" && view.cullingMask == -1,
                "Spermville retains its measured single actual Base camera");
            foreach (var owner in report.legacyFollows) Require(!owner.enabled, "Spermville legacy follow remains disabled");
        }
        identityPhase = "active_run"; strictRendering = true;
        RenderPipelineManager.beginCameraRendering += IdentityRender;
        RenderPipelineManager.endCameraRendering += IdentityRenderCompleted;
    }
    void CheckRenderError()
    {
        if (identityError != null) throw new InvalidOperationException("Actual render camera proof failed", identityError);
    }
    void LateUpdate()
    {
        if (!strictRendering || identityError != null) return;
        try
        {
            if (lastExpectedFrame >= 0) VerifyRenderFrame(lastExpectedFrame);
            lastExpectedFrame = -1;
            if (!BGRun.Active) return;
            int frame = Time.frameCount;
            var expected = new HashSet<int>();
            foreach (var renderer in geometry)
                if (renderer && renderer.enabled && renderer.gameObject.activeInHierarchy) expected.Add(renderer.GetInstanceID());
            if (expected.Count == 0) throw new InvalidOperationException("Active player has no enabled geometry at frame " + frame);
            expectedRenderers.Add(frame, expected); report.activeRenderFrames.Add(frame); lastExpectedFrame = frame;
        }
        catch (Exception error) { RecordRenderFailure(error); }
    }
    void RecordRenderFailure(Exception error)
    {
        if (identityError != null) return;
        identityError = error; report.renderFailures++;
    }
    void RenderRequire(bool expected, string message)
    {
        report.checks++;
        if (!expected) throw new InvalidOperationException("frame " + Time.frameCount + ": " + message);
    }
    static bool SameMatrix(Matrix4x4 a, Matrix4x4 b)
    {
        for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > .0001f) return false;
        return true;
    }
    void CheckRenderAssociation(Camera camera)
    {
        var data = view.GetComponent<UniversalAdditionalCameraData>();
        if (dragon)
        {
            var oldFollow = authoredCamera.GetComponent("CameraFollowDragon") as Behaviour;
            RenderRequire(view == authoredCamera && follow.GetComponent<Camera>() == view && data.renderType == CameraRenderType.Base &&
                oldFollow && !oldFollow.enabled, "original Base exclusively owns follow/fit/shake while legacy follow stays disabled");
            RenderRequire(camera == view || data.cameraStack.Contains(camera), "character rendering camera belongs to the original Base stack");
            foreach (var overlay in data.cameraStack)
            {
                RenderRequire(overlay && overlay.transform.parent == view.transform && overlay.transform.localPosition.sqrMagnitude < .00000001f &&
                    Quaternion.Angle(overlay.transform.localRotation, Quaternion.identity) < .001f && (overlay.transform.localScale - Vector3.one).sqrMagnitude < .00000001f &&
                    overlay.GetComponent<UniversalAdditionalCameraData>().renderType == CameraRenderType.Overlay && overlay.cullingMask == 128,
                    "original Overlay retains authored identity-local pose scale and Dragon layer");
                RenderRequire(SameMatrix(view.worldToCameraMatrix, overlay.worldToCameraMatrix) && SameMatrix(view.projectionMatrix, overlay.projectionMatrix) &&
                    view.rect == overlay.rect && view.pixelRect == overlay.pixelRect && Mathf.Abs(view.aspect - overlay.aspect) < .0001f &&
                    Mathf.Abs(view.fieldOfView - 100f) < .0001f && Mathf.Abs(overlay.fieldOfView - 100f) < .0001f && view.cullingMask == 55,
                    "actual final Base and Overlay projections agree after ordinary native shake and safety");
            }
        }
        else RenderRequire(camera == view && follow.GetComponent<Camera>() == view && data.renderType == CameraRenderType.Base && view.cullingMask == -1,
            "all Spermville character layers render through the unchanged actual game Base");
        report.renderAssociationChecks++;
    }
    void CheckRenderVertex(Camera camera, Renderer renderer, Vector3 world, int vertex, string stream)
    {
        var p = camera.WorldToViewportPoint(world); report.strictRenderVertexChecks++;
        if (p.z <= 0 || p.x < .015f || p.x > .985f || p.y < .015f || p.y > .985f || !float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z))
            throw new InvalidOperationException("frame " + Time.frameCount + "/" + identityPhase + "/camera " + camera.GetInstanceID() + " " + Hierarchy(camera.transform) +
                "/renderer " + renderer.GetInstanceID() + " " + Hierarchy(renderer.transform) + "/layer " + renderer.gameObject.layer +
                "/vertex " + vertex + "/" + stream + " world " + world.ToString("R") + " viewport " + p.ToString("R"));
    }
    void VerifyRenderFrame(int frame)
    {
        CheckRenderError();
        if (!expectedRenderers.TryGetValue(frame, out var expected) || verifiedFrames.Contains(frame)) return;
        if (!frameRenders.TryGetValue(frame, out var renders)) throw new InvalidOperationException("Missing actual render passes at active frame " + frame);
        var covered = new HashSet<int>();
        foreach (var render in renders)
        {
            if (!render.completed) throw new InvalidOperationException("Incomplete actual render pass at frame " + frame + " camera " + render.camera.id);
            foreach (var renderer in render.renderers) covered.Add(renderer.id);
        }
        if (!expected.IsSubsetOf(covered)) throw new InvalidOperationException("Missing completed character layer coverage at active frame " + frame);
        foreach (var renderer in geometry)
            if (renderer is SkinnedMeshRenderer && expected.Contains(renderer.GetInstanceID()) && !renderer.isVisible)
                throw new InvalidOperationException("Original skin failed actual Unity culling admission at completed frame " + frame);
        verifiedFrames.Add(frame); report.completedPlayerFrames.Add(frame); report.checks++;
    }
    IEnumerator IdentityRun()
    {
        InventoryIntegration();
        RenderPipelineManager.beginCameraRendering += IdentityRender;
        RenderPipelineManager.endCameraRendering += IdentityRenderCompleted;
        int[,] sizes = { { 720, 1280 }, { 720, 1600 }, { 1280, 720 } };
        for (int aspect = 0; aspect < 3; aspect++)
        {
            identityCapturing = false;
            int width = sizes[aspect, 0], height = sizes[aspect, 1]; Screen.SetResolution(width, height, false);
            yield return Until(() => Screen.width == width && Screen.height == height, "diagnostic actual resolution " + width + "x" + height, 5);
            yield return Fresh();
            Touch(7, new Vector2(.5f, .5f), TouchPhase.Began); yield return Frames(2);
            Touch(7, new Vector2(.56f, .46f), TouchPhase.Moved);
            identityPhase = "identity_motion_" + aspect; identityCapturing = true;
            double end = Now + 1.7;
            while (Now < end)
            {
                yield return new WaitForEndOfFrame();
                if (identityError != null) throw identityError;
                var p = view.WorldToViewportPoint(follow.Target.position);
                report.samples.Add(new Sample { phase = identityPhase, realtime = (float)Now, x = p.x, y = p.y, depth = p.z });
            }
            yield return IdentityShot("identity_" + aspect);
            identityCapturing = false; input = default;
        }
        RenderPipelineManager.beginCameraRendering -= IdentityRender;
        RenderPipelineManager.endCameraRendering -= IdentityRenderCompleted;
        Require(report.cameraInventory.Count > 0 && report.renderFrames.Count > 0 && report.captureFrames.Count == 3,
            "diagnostic inventory actual render passes and synchronous same-frame captures are complete");
        bool legacyOnAuthored = false;
        foreach (var owner in report.legacyFollows) if (owner.cameraId == report.authoredCameraId && owner.enabled && owner.active) legacyOnAuthored = true;
        bool selectedOverlay = false;
        foreach (var camera in report.cameraInventory) if (camera.id == report.gameCameraId && camera.role == "Overlay") selectedOverlay = true;
        report.expectedAssociationFound = dragon && authoredCamera && view != authoredCamera && selectedOverlay && legacyOnAuthored;
        report.identityFinding = report.expectedAssociationFound
            ? "Selected helper/game camera is the authored base's tagged overlay while the base legacy follow remains active; actual layer-specific render projections are recorded."
            : "Expected overlay/base association was not observed; camera inventory and actual layer-specific render projections are retained without product acceptance.";
        if (!dragon) report.identityFinding = "Spermville actual enabled-camera and character layer associations recorded; no Dragonio camera-stack assumption applied.";
        report.results.Add("DIAGNOSTIC " + report.identityFinding);
    }
    IEnumerator IdentityShot(string name)
    {
        yield return new WaitForEndOfFrame();
        CheckRenderError();
        int frame = Time.frameCount;
        if (strictRendering)
        {
            Require(expectedRenderers.ContainsKey(frame), "product capture belongs to an observed active gameplay render frame");
            VerifyRenderFrame(frame);
        }
        var binding = new CaptureIdentity { file = name + ".png", frame = frame, width = Screen.width, height = Screen.height };
        foreach (var render in report.renderFrames) if (render.frame == frame && render.completed) binding.renderedCameraIds.Add(render.camera.id);
        Require(binding.renderedCameraIds.Count > 0, "synchronous capture binds completed actual camera render passes in the same frame");
        var texture = ScreenCapture.CaptureScreenshotAsTexture();
        Require(texture && texture.width == Screen.width && texture.height == Screen.height, "synchronous native framebuffer dimensions match the recorded frame");
        File.WriteAllBytes(Path.Combine(output, binding.file), texture.EncodeToPNG()); Destroy(texture);
        report.screenshots.Add(binding.file); report.captureFrames.Add(binding);
        if (strictRendering) report.renderCaptureChecks++;
        yield return null;
    }
    void IdentityRenderCompleted(ScriptableRenderContext context, Camera camera)
    {
        if (!identityCapturing && !strictRendering) return;
        for (int i = report.renderFrames.Count - 1; i >= 0; i--)
            if (report.renderFrames[i].frame == Time.frameCount && report.renderFrames[i].camera.id == camera.GetInstanceID())
            { report.renderFrames[i].completed = true; break; }
    }
    void IdentityRender(ScriptableRenderContext context, Camera camera)
    {
        if ((!identityCapturing && !(strictRendering && BGRun.Active)) || identityError != null) return;
        try
        {
            var render = new RenderIdentity { frame = Time.frameCount, realtime = (float)Now, phase = identityPhase,
                camera = Identify(camera), headViewport = camera.WorldToViewportPoint(follow.Target.position),
                cachedHelperEnvelopeProjection = IdentityRect(camera, (List<Vector3>)Get(follow, "corners")) };
            report.renderFrames.Add(render);
            if (!frameRenders.TryGetValue(render.frame, out var passes)) { passes = new List<RenderIdentity>(); frameRenders.Add(render.frame, passes); }
            passes.Add(render);
            bool associationChecked = false;
            foreach (var renderer in geometry)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy || (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0) continue;
                if (strictRendering && !associationChecked)
                {
                    CheckRenderAssociation(camera); associationChecked = true;
                    var head = render.headViewport; var envelope = render.cachedHelperEnvelopeProjection;
                    RenderRequire(head.z > 0 && head.x >= .095f && head.x <= .905f && head.y >= .115f && head.y <= .885f,
                        "actual render camera keeps the player/head safely on screen");
                    RenderRequire(envelope.xMin >= .025f && envelope.xMax <= .975f && envelope.yMin >= .025f && envelope.yMax <= .975f,
                        "actual render camera contains the complete current helper envelope");
                }
                var row = new RendererIdentity { id = renderer.GetInstanceID(), layer = renderer.gameObject.layer,
                    hierarchy = Hierarchy(renderer.transform), type = renderer.GetType().Name, unityIsVisible = renderer.isVisible, minimumDepth = float.PositiveInfinity };
                render.renderers.Add(row);
                foreach (var material in renderer.sharedMaterials) if (material)
                    row.materials.Add(material.name + "/" + (material.shader ? material.shader.name : "no-shader"));
                Mesh mesh = null; var world = new List<Vector3>();
                if (renderer is SkinnedMeshRenderer skin)
                {
                    if (!baked.TryGetValue(skin, out mesh)) { mesh = new Mesh(); baked.Add(skin, mesh); }
                    skin.BakeMesh(mesh, true); CheckPairedSkinWorld(skin, mesh, identityPhase, false);
                    world.AddRange(skinSources[skin].primaryWorld); row.vertexSpace = "paired-native-skin-world-v1";
                }
                else if (renderer == membraneRenderer && !dragon)
                {
                    membraneRenderer.GetPropertyBlock(membraneProperties);
                    for (int i = 0; i < membraneVertices.Length; i++) world.Add(membrane.transform.TransformPoint(JellyVertex(membraneVertices[i], membraneNormals[i], membraneProperties)));
                    var visual = Get(Get(game, "player"), "visual");
                    world.Add((Vector3)visual.GetType().GetProperty("DiagnosticTailTip").GetValue(visual));
                    if (strictRendering) report.strictFlagellumRenderPoses++;
                    row.vertexSpace = "unchanged-jelly-equation-at-native-mesh-properties";
                }
                else
                {
                    var filter = renderer.GetComponent<MeshFilter>(); mesh = filter ? filter.sharedMesh : null;
                    if (mesh && mesh.isReadable)
                    {
                        vertices.Clear(); mesh.GetVertices(vertices);
                        foreach (var vertex in vertices) world.Add(renderer.transform.TransformPoint(vertex));
                        row.vertexSpace = "current-native-mesh-vertices";
                    }
                    else { AddIdentityBounds(world, renderer.bounds); row.vertexSpace = "declared-renderer-shader-envelope"; }
                }
                var proxy = new List<Vector3>(); AddIdentityBounds(proxy, renderer.bounds);
                row.rendererBoundsProjection = IdentityRect(camera, proxy);
                if (!(renderer is SkinnedMeshRenderer) && mesh)
                {
                    proxy.Clear(); var local = mesh.bounds;
                    for (int i = 0; i < 8; i++) proxy.Add(renderer.transform.TransformPoint(local.center + Vector3.Scale(local.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                    row.currentMeshBoundsProjection = IdentityRect(camera, proxy);
                }
                var rect = IdentityRect(camera, world); row.vertices = world.Count;
                row.selectedViewProjection = IdentityRect(view, world);
                if (authoredCamera) row.authoredViewProjection = IdentityRect(authoredCamera, world);
                row.left = rect.xMin; row.right = rect.xMax; row.bottom = rect.yMin; row.top = rect.yMax;
                for (int vertex = 0; vertex < world.Count; vertex++)
                {
                    var point = world[vertex];
                    row.minimumDepth = Mathf.Min(row.minimumDepth, camera.WorldToViewportPoint(point).z);
                    row.rendererBoundsContainVertices &= renderer.bounds.Contains(point);
                    if (!(renderer is SkinnedMeshRenderer) && mesh) row.currentMeshBoundsContainVertices &= mesh.bounds.Contains(renderer.transform.InverseTransformPoint(point));
                    if (strictRendering) CheckRenderVertex(camera, renderer, point, vertex, row.vertexSpace);
                }
                if (strictRendering && renderer is SkinnedMeshRenderer currentSkin)
                {
                    var source = skinSources[currentSkin];
                    row.secondarySkinProjection = IdentityRect(camera, source.secondaryWorld);
                    row.twoBoneSkinProjection = IdentityRect(camera, source.twoBoneWorld);
                    for (int vertex = 0; vertex < source.positions.Length; vertex++)
                    {
                        CheckRenderVertex(camera, renderer, source.secondaryWorld[vertex], vertex, "falseBakeTR");
                        CheckRenderVertex(camera, renderer, source.twoBoneWorld[vertex], vertex, "twoBoneLBS");
                    }
                    row.checkedSkinStreams = 3; report.strictSkinRenderPoses++; report.strictSkinRenderVertexChecks += source.positions.Length * 3;
                }
                row.cropped = row.minimumDepth <= 0 || row.left < 0 || row.right > 1 || row.bottom < 0 || row.top > 1;
                report.actualCameraCropObserved |= row.cropped;
            }
        }
        catch (Exception error) { RecordRenderFailure(error); }
    }
    static void AddIdentityBounds(List<Vector3> world, Bounds bounds)
    {
        for (int i = 0; i < 8; i++) world.Add(bounds.center + Vector3.Scale(bounds.extents,
            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
    }
    static Rect IdentityRect(Camera camera, IList<Vector3> world)
    {
        Rect rect = default; bool first = true;
        foreach (var point in world)
        {
            Vector2 p = camera.WorldToViewportPoint(point);
            if (first) { rect = new Rect(p, Vector2.zero); first = false; }
            else rect = Rect.MinMaxRect(Mathf.Min(rect.xMin, p.x), Mathf.Min(rect.yMin, p.y), Mathf.Max(rect.xMax, p.x), Mathf.Max(rect.yMax, p.y));
        }
        return rect;
    }
    IEnumerator Fresh()
    {
        input = default;
        if (BGRun.Active) { BGRun.End("camera-review-restart"); game.CleanupRun(); BGShell.I.ShowMenu(); }
        BGShell.I.CloseAllModals(); BGShell.I.StartRun();
        yield return Until(() => BGShell.I.Current == BGShell.State.Playing && BGRun.Active, "ordinary native run starts");
        yield return Frames(3);
        if (!dragon)
        {
            foreach (var actor in (IEnumerable)Get(game, "npcs")) { Set(actor, "alive", false); ((Transform)Get(actor, "t")).gameObject.SetActive(false); }
            foreach (Transform food in (IEnumerable)Get(game, "food")) food.gameObject.SetActive(false);
        }
        if (BGShake.I) BGShake.I.trauma = 0;
    }
    void SampleCamera(string phase, bool strict = true)
    {
        identityPhase = phase; CheckRenderError(); if (strictRendering) VerifyRenderFrame(Time.frameCount);
        var p = view.WorldToViewportPoint(follow.Target.position);
        if (strict) Require(p.z > 0 && p.x >= .095f && p.x <= .905f && p.y >= .115f && p.y <= .885f, phase + " actual player/head stays safely on screen");
        Require(follow.TryGeometryViewportBounds(out var extent) && follow.GeometryPointCount >= 8 &&
            extent.xMin >= .025f && extent.xMax <= .975f && extent.yMin >= .025f && extent.yMax <= .975f,
            phase + " complete visible player geometry including wings or connected flagellum remains inside screen");
        if (++geometryFrame % 6 == 0) CheckRenderedVertices(phase);
        var cp = view.transform.position;
        report.samples.Add(new Sample { phase = phase, realtime = (float)Now, x = p.x, y = p.y, depth = p.z,
            cameraX = cp.x, cameraY = cp.y, cameraZ = cp.z, pointerX = follow.PointerPosition.x / Screen.width,
            pointerY = follow.PointerPosition.y / Screen.height, pointerOwned = follow.PointerOwned,
            acceleration = follow.Acceleration, lag = follow.LateralFollowLag,
            geometryLeft = extent.xMin, geometryRight = extent.xMax, geometryBottom = extent.yMin, geometryTop = extent.yMax,
            geometryPoints = follow.GeometryPointCount, fittedDepth = follow.FittedDepth, minimumDepth = follow.MinimumFramingDepth,
            shakeOffset = BGShake.I ? ((Vector3)Get(BGShake.I, "lastOffset")).magnitude : 0,
            shakeRoll = BGShake.I ? Quaternion.Angle(Quaternion.identity, (Quaternion)Get(BGShake.I, "lastRot")) : 0 });
        report.motionFrames++;
    }
    IEnumerator Run()
    {
        yield return Until(() => BGShell.I && BGShell.I.Game, "native shell initialized");
        game = BGShell.I.Game; dragon = game.GetType().Name == "DragonGame";
        report.game = dragon ? "dragonsnake" : "darwinblobs"; report.buildGuid = Application.buildGUID; report.version = Application.version;
        view = (Camera)Get(game, "cam"); follow = view.GetComponent<FingerAwareFollow>();
        Require(follow && follow.Target, "actual game configures the bounded camera");
        CacheRenderedGeometry();
        if (identityProbe) { yield return IdentityRun(); finished = true; yield break; }
        BeginProductGuard();
        yield return new WaitForSecondsRealtime(1);
        CheckPointerOwnership();
        int[,] resolutions = { { 720, 1280 }, { 720, 1600 }, { 1280, 720 } };
        for (int aspect = 0; aspect < 3; aspect++)
        {
            int width = resolutions[aspect, 0], height = resolutions[aspect, 1];
            Screen.SetResolution(width, height, false);
            yield return Until(() => Screen.width == width && Screen.height == height, "actual camera resolution " + width + "x" + height, 5);
            yield return Fresh();
            if (!dragon && aspect == 0)
            {
                yield return GrowthRestart(); yield return Fresh();
                yield return SimultaneousDash(); yield return Fresh();
            }
            Touch(7, new Vector2(.5f, .5f), TouchPhase.Began); yield return Frames(2);
            Touch(7, new Vector2(.56f, .46f), TouchPhase.Moved);
            double end = Now + 1.65;
            float startDistance = 0;
            while (Now < end)
            {
                yield return new WaitForEndOfFrame();
                SampleCamera("touch_motion_" + aspect);
                startDistance = Mathf.Max(startDistance, report.samples[report.samples.Count - 1].lag);
            }
            Require(follow.PointerOwned, "production movement input owns the camera pointer");
            var head = view.WorldToScreenPoint(follow.Target.position);
            float separation = Vector2.Distance(new Vector2(head.x, head.y), follow.PointerPosition) / Mathf.Min(Screen.width, Screen.height);
            Require(separation >= .17f, "smooth framing separates the head from a center-near finger");
            Require(startDistance > .05f && follow.FollowSeconds >= .19f && follow.FollowSeconds <= .266f, "camera preserves a bounded lazy acceleration response");
            yield return Shot("finger_" + aspect);
            // Reverse the real production steering while the intact wings/tail
            // keep animating. A head-only or spine-only bound fails this witness.
            Touch(7, new Vector2(.44f, .54f), TouchPhase.Moved); report.directionReversals++;
            end = Now + 1.35;
            while (Now < end) { yield return new WaitForEndOfFrame(); SampleCamera("reverse_motion_" + aspect); }
            yield return Shot("reverse_" + aspect);
            BGJuice.Shake(1f);
            double shakeEnd = Now + 1.05; float maximumOffset = 0, maximumRoll = 0; bool shakeShot = false;
            while (Now < shakeEnd)
            {
                BGShake.I.trauma = 1f;
                yield return new WaitForEndOfFrame(); SampleCamera("max_shake_" + aspect); report.maximumTraumaFrames++;
                maximumOffset = Mathf.Max(maximumOffset, ((Vector3)Get(BGShake.I, "lastOffset")).magnitude);
                maximumRoll = Mathf.Max(maximumRoll, Quaternion.Angle(Quaternion.identity, (Quaternion)Get(BGShake.I, "lastRot")));
                if (!shakeShot && Now > shakeEnd - .45) { shakeShot = true; yield return Shot("shake_" + aspect); }
            }
            Require(maximumOffset > .003f && maximumRoll > .02f, "maximum native trauma actually translates and rolls the camera while complete geometry stays visible");
            BGShake.I.trauma = 0; yield return Frames(3);
            Touch(7, new Vector2(.56f, .46f), TouchPhase.Canceled); yield return Frames(3);
            Require(!follow.PointerOwned, "touch cancellation releases the production camera pointer");
            BGShell.I.Pause(); yield return Frames(3);
            var paused = view.transform.position;
            Touch(8, new Vector2(.4f, .6f), TouchPhase.Began); yield return Frames(5);
            Require(!follow.PointerOwned && Vector3.Distance(paused, view.transform.position) < .001f, "pause blocks hidden pointer and camera drift");
            BGShell.I.Resume(); Touch(8, new Vector2(.4f, .6f), TouchPhase.Stationary); yield return Frames(3);
            Require(!follow.PointerOwned, "resume does not inherit a finger held over the pause card");
            input = default;
            follow.Target.position += view.transform.right * 90f + view.transform.up * 60f;
            yield return Frames(2); SampleCamera("rapid_relocation_" + aspect);
            yield return Fresh(); yield return Frames(4);
            Require(!follow.PointerOwned, "restart clears pointer state and spring history"); SampleCamera("restart_" + aspect);
            if (!dragon)
            {
                float minimum = follow.MinimumFramingDepth;
                Require(minimum > 0 && follow.FittedDepth <= minimum * 1.15f && view.WorldToViewportPoint(follow.Target.position).z <= minimum * 1.25f,
                    "fresh restart fitting uses reset character geometry and cannot retain prior stress-tail zoom");
                report.restartReadabilityChecks++;
            }
        }
        Require(report.renderedGeometryFrames >= 12 && report.renderedVertexChecks > 1000 && report.directionReversals == 3,
            "independent deformed native vertex projections cover complete geometry across aspects and reversals");
        Require(dragon ? report.wingPoseSamples >= 12 : report.flagellumSamples >= 12,
            "moving wings or shader-deformed connected flagellum have independent native geometry witnesses");
        Require(report.maximumTraumaFrames >= 30, "final post-shake geometry covers maximum native trauma at all aspects");
        if (dragon)
        {
            Require(report.skins.Count > 0, "original imported skin has complete paired-native-world evidence");
            foreach (var skin in report.skins)
                Require(skin.sampledPoses >= 12 && skin.nonUnitScalePoses > 0 && skin.worldVerticesChecked == skin.vertices * skin.sampledPoses,
                    "both predetermined native world streams and two-bone LBS cover every imported vertex across many poses including nonunit scale");
        }
        if (dragon) yield return Visitor();
        finished = true;
    }
    IEnumerator SimultaneousDash()
    {
        foreach (var mutation in (IEnumerable)Get(game, "muts")) if ((string)Get(mutation, "id") == "dash") Set(mutation, "lv", 1);
        Set(game, "dashCd", 0f);
        input = new MovementPointer.Frame { contacts = new[] { Contact(11, new Vector2(.42f, .43f), TouchPhase.Began), Contact(12, new Vector2(.8f, .3f), TouchPhase.Began) } };
        yield return Frames(1);
        var pointer = (MovementPointer)Get(game, "movementPointer");
        Require(pointer.Active && pointer.Owner == 11 && pointer.SecondaryBeganCount == 1 && (float)Get(game, "dashT") > 0 && (float)Get(game, "dashCd") > 2f,
            "simultaneous initial two-finger begin preserves first movement owner and invokes the real original Dash");
        float cooldown = (float)Get(game, "dashCd");
        input = new MovementPointer.Frame { contacts = new[] { Contact(12, new Vector2(.8f, .3f), TouchPhase.Stationary), Contact(11, new Vector2(.42f, .43f), TouchPhase.Stationary) } };
        yield return Frames(5);
        Require(pointer.Owner == 11 && pointer.SecondaryBeganCount == 0 && (float)Get(game, "dashCd") < cooldown,
            "held/reordered second finger neither steals movement nor retriggers dash");
        input = default;
    }
    IEnumerator GrowthRestart()
    {
        var actor = Get(game, "player"); var root = (Transform)Get(actor, "t"); var visual = Get(actor, "visual");
        Set(actor, "size", 3f); root.localScale = Vector3.one * 3f; Call(visual, "ResetMotion");
        Call(game, "Tint", actor, Get(game, "playerColor"));
        yield return new WaitForSecondsRealtime(.45f);
        float grown = follow.FittedDepth;
        Require(grown >= (float)Get(game, "camH") * 2f, "native grown actor exercises the original size-dependent camera distance");
        yield return Fresh(); yield return Frames(4);
        float fresh = follow.MinimumFramingDepth;
        Require((float)Get(Get(game, "player"), "size") == 1f && follow.FittedDepth <= fresh * 1.15f &&
            view.WorldToViewportPoint(follow.Target.position).z <= fresh * 1.25f,
            "growth-to-restart refreshes scale membrane controls and base offset before fitting a readable fresh actor");
        SampleCamera("growth_restart"); report.growthRestartChecks++;
    }
    void CacheRenderedGeometry()
    {
        if (dragon)
        {
            var source = (Component)Get(game, "dragon");
            var unique = new HashSet<Renderer>(source.GetComponentsInChildren<Renderer>(true));
            var wings = Get(game, "playerWings");
            var root = (Transform)wings.GetType().GetProperty("VisualRoot").GetValue(wings);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) unique.Add(renderer);
            foreach (var renderer in unique)
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer) geometry.Add(renderer);
            Require(geometry.Count >= 3 && follow.GeometryRendererCount >= geometry.Count,
                "camera and independent review cache authored dragon body head and complete wing meshes");
            Require(follow.SkinnedBoneEnvelopeCount == 9, "all nine original imported skin bones own complete current-pose camera envelopes");
        }
        else
        {
            membrane = follow.Target.Find("PlayerMesh").GetComponent<MeshFilter>();
            membraneRenderer = membrane.GetComponent<Renderer>();
            Require(membrane && membrane.sharedMesh && membrane.sharedMesh.isReadable,
                "original membrane mesh supplies actual vertices for independent shader projection");
            membraneVertices = membrane.sharedMesh.vertices; membraneNormals = membrane.sharedMesh.normals;
            membraneProperties = new MaterialPropertyBlock();
            Require(membraneVertices.Length > 20 && membraneVertices.Length == membraneNormals.Length,
                "original membrane positions and normals remain complete");
        }
    }
    void CheckRenderedVertices(string phase)
    {
        int checkedNow = 0;
        if (dragon)
        {
            foreach (var renderer in geometry)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    if (!baked.TryGetValue(skin, out mesh)) { mesh = new Mesh(); baked.Add(skin, mesh); }
                    // This fixed primary conversion is established by the retained
                    // actual nonunit-scale calibration, never selected by cropping.
                    skin.BakeMesh(mesh, true);
                    CheckPairedSkinWorld(skin, mesh, phase);
                    Require(skin.isVisible, "original skinned renderer remains admitted by Unity culling during full-body framing");
                }
                else
                {
                    var filter = renderer.GetComponent<MeshFilter>(); if (!filter) continue; mesh = filter.sharedMesh;
                }
                Require(mesh && mesh.isReadable, "visible authored dragon/wing mesh remains independently readable");
                vertices.Clear(); mesh.GetVertices(vertices);
                for (int i = 0; i < vertices.Count; i++) { CheckVertex(renderer.transform.TransformPoint(vertices[i]), phase + "/" + renderer.name + "/" + mesh.name + "/vertex" + i); checkedNow++; }
            }
            report.wingPoseSamples++;
        }
        else
        {
            membraneRenderer.GetPropertyBlock(membraneProperties);
            for (int i = 0; i < membraneVertices.Length; i++)
            {
                var vertex = JellyVertex(membraneVertices[i], membraneNormals[i], membraneProperties);
                CheckVertex(membrane.transform.TransformPoint(vertex), phase); checkedNow++;
            }
            var visual = Get(Get(game, "player"), "visual");
            var tip = (Vector3)visual.GetType().GetProperty("DiagnosticTailTip").GetValue(visual);
            CheckVertex(tip, phase); checkedNow++; report.flagellumSamples++;
        }
        Require(checkedNow > 20, phase + " independently projects rendered character vertices after native deformation");
        report.renderedVertexChecks += checkedNow; report.renderedGeometryFrames++;
    }
    void CheckVertex(Vector3 world, string phase)
    {
        var p = view.WorldToViewportPoint(world);
        if (p.z <= 0 || p.x < .015f || p.x > .985f || p.y < .015f || p.y > .985f)
            throw new InvalidOperationException(phase + " rendered character vertex cropped: " + p);
    }
    void CheckPairedSkinWorld(SkinnedMeshRenderer skin, Mesh bakedTrue, string phase, bool enforceCrop = true)
    {
        if (!skinSources.TryGetValue(skin, out var source))
        {
            var mesh = skin.sharedMesh; var positions = mesh.vertices; var weights = mesh.boneWeights; var bind = mesh.bindposes; var bones = skin.bones;
            var evidence = new SkinEvidence { renderer = skin.name, mesh = mesh.name, vertices = positions.Length, weights = weights.Length,
                bones = bones.Length, bindposes = bind.Length, blendShapes = mesh.blendShapeCount, quality = (int)skin.quality,
                gpuQuality = (int)QualitySettings.skinWeights, localScale = skin.transform.localScale, lossyScale = skin.transform.lossyScale,
                minimumLocalScale = skin.transform.localScale, maximumLocalScale = skin.transform.localScale,
                minimumLossyScale = skin.transform.lossyScale, maximumLossyScale = skin.transform.lossyScale };
            report.skins.Add(evidence);
            Require(mesh.isReadable && positions.Length == weights.Length && positions.Length == bakedTrue.vertexCount &&
                bones.Length == bind.Length && bones.Length == 9 && mesh.blendShapeCount == 0,
                "actual imported skin duplicates preserve complete vertex/weight/bone/bind-pose correspondence and zero blend shapes");
            source = new SkinSource { mesh = mesh, positions = positions, weights = weights, bind = bind, bones = bones, evidence = evidence,
                primaryWorld = new Vector3[positions.Length], secondaryWorld = new Vector3[positions.Length], twoBoneWorld = new Vector3[positions.Length] };
            skinSources.Add(skin, source); secondaryBaked.Add(skin, new Mesh());
        }
        var row = source.evidence; var activeBones = skin.bones;
        Require(skin.sharedMesh == source.mesh && source.mesh.vertexCount == source.positions.Length &&
            source.mesh.bindposeCount == source.bind.Length && activeBones.Length == source.bones.Length && bakedTrue.vertexCount == source.positions.Length,
            "every sampled native pose retains all original imported vertices bones and bind poses");
        Require((int)QualitySettings.skinWeights == 2 && ((int)skin.quality == 0 || (int)skin.quality == 2),
            "actual renderer uses the predetermined measured two-bone skinning contract");
        row.sampledPoses++; row.worldVerticesChecked += source.positions.Length;
        row.minimumLocalScale = Vector3.Min(row.minimumLocalScale, skin.transform.localScale); row.maximumLocalScale = Vector3.Max(row.maximumLocalScale, skin.transform.localScale);
        row.minimumLossyScale = Vector3.Min(row.minimumLossyScale, skin.transform.lossyScale); row.maximumLossyScale = Vector3.Max(row.maximumLossyScale, skin.transform.lossyScale);
        if ((skin.transform.lossyScale - Vector3.one).sqrMagnitude > .0001f) row.nonUnitScalePoses++;
        var matrices = new Matrix4x4[activeBones.Length];
        for (int bone = 0; bone < activeBones.Length; bone++)
        {
            Require(activeBones[bone] && activeBones[bone] == source.bones[bone], "original skin bone identity remains complete");
            matrices[bone] = activeBones[bone].localToWorldMatrix * source.bind[bone];
        }
        var falseMesh = secondaryBaked[skin]; skin.BakeMesh(falseMesh, false);
        var trueVertices = bakedTrue.vertices; var falseVertices = falseMesh.vertices;
        Require(trueVertices.Length == source.positions.Length && falseVertices.Length == source.positions.Length,
            "independent explicit true and false snapshots both retain every imported vertex");
        var rigid = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
        var amounts = new float[4]; var indices = new int[4]; int[] policies = { 1, 2, 4 };
        for (int vertex = 0; vertex < source.positions.Length; vertex++)
        {
            var weight = source.weights[vertex];
            amounts[0] = weight.weight0; amounts[1] = weight.weight1; amounts[2] = weight.weight2; amounts[3] = weight.weight3;
            indices[0] = weight.boneIndex0; indices[1] = weight.boneIndex1; indices[2] = weight.boneIndex2; indices[3] = weight.boneIndex3;
            float sum = 0;
            for (int i = 0; i < 4; i++)
            {
                if (!float.IsFinite(amounts[i]) || amounts[i] < 0 || amounts[i] > 0 && (indices[i] < 0 || indices[i] >= activeBones.Length))
                    throw new InvalidOperationException("Invalid actual imported influence at " + vertex);
                sum += amounts[i];
            }
            row.maximumWeightSumError = Mathf.Max(row.maximumWeightSumError, Mathf.Abs(sum - 1));
            if (Mathf.Abs(sum - 1) > .0001f) throw new InvalidOperationException("Unnormalized actual imported weights at " + vertex);
            for (int i = 0; i < 3; i++) for (int j = i + 1; j < 4; j++) if (amounts[j] > amounts[i])
            { float value = amounts[i]; amounts[i] = amounts[j]; amounts[j] = value; int index = indices[i]; indices[i] = indices[j]; indices[j] = index; }
            var primary = skin.transform.TransformPoint(trueVertices[vertex]);
            var secondary = rigid.MultiplyPoint3x4(falseVertices[vertex]);
            source.primaryWorld[vertex] = primary; source.secondaryWorld[vertex] = secondary;
            row.maximumPairedWorldResidual = Mathf.Max(row.maximumPairedWorldResidual, Vector3.Distance(primary, secondary));
            var falseTrs = skin.transform.TransformPoint(falseVertices[vertex]); var trueTr = rigid.MultiplyPoint3x4(trueVertices[vertex]);
            for (int policy = 0; policy < policies.Length; policy++)
            {
                float admitted = 0; var expected = Vector3.zero;
                for (int i = 0; i < policies[policy]; i++) if (amounts[i] > 0)
                { expected += matrices[indices[i]].MultiplyPoint3x4(source.positions[vertex]) * amounts[i]; admitted += amounts[i]; }
                expected /= admitted;
                row.falseTrs[policy] = Mathf.Max(row.falseTrs[policy], Vector3.Distance(expected, falseTrs));
                row.falseTr[policy] = Mathf.Max(row.falseTr[policy], Vector3.Distance(expected, secondary));
                row.trueTrs[policy] = Mathf.Max(row.trueTrs[policy], Vector3.Distance(expected, primary));
                row.trueTr[policy] = Mathf.Max(row.trueTr[policy], Vector3.Distance(expected, trueTr));
                if (policies[policy] == 2)
                {
                    source.twoBoneWorld[vertex] = expected;
                    row.maximumPrimaryTwoBoneResidual = Mathf.Max(row.maximumPrimaryTwoBoneResidual, Vector3.Distance(primary, expected));
                    row.maximumSecondaryTwoBoneResidual = Mathf.Max(row.maximumSecondaryTwoBoneResidual, Vector3.Distance(secondary, expected));
                }
            }
        }
        Require(row.maximumPairedWorldResidual <= .002f && row.maximumPrimaryTwoBoneResidual <= .002f && row.maximumSecondaryTwoBoneResidual <= .002f,
            "both fixed native world conversions independently match predetermined two-bone LBS at every pose and imported vertex");
        if (enforceCrop) for (int vertex = 0; vertex < source.positions.Length; vertex++)
        {
            string context = phase + "/" + skin.name + "/" + source.mesh.name + "/vertex" + vertex;
            CheckVertex(source.primaryWorld[vertex], context + "/trueBakeTRS");
            CheckVertex(source.secondaryWorld[vertex], context + "/falseBakeTR");
            CheckVertex(source.twoBoneWorld[vertex], context + "/twoBoneLBS");
        }
    }
    // Independent CPU evaluation of the existing unchanged DarwinJelly vertex
    // shader at actual native mesh positions/property blocks and scaled time.
    static Vector3 JellyVertex(Vector3 source, Vector3 normal, MaterialPropertyBlock properties)
    {
        var p = source;
        float speed = properties.GetFloat("_Speed"), gulp = properties.GetFloat("_Gulp");
        float t = Time.time * 3.1f + properties.GetFloat("_Phase");
        float ripple = Mathf.Sin(p.x * 9 + t) * Mathf.Sin(p.z * 8 - t * .7f) * .022f;
        p += normal * (ripple + Mathf.Sin(p.z * 9 - t * 2) * gulp * .018f);
        float blend = Mathf.InverseLerp(-.45f, .05f, p.z); blend = blend * blend * (3 - 2 * blend);
        p.z -= (1 - blend) * speed * .12f;
        p.x *= 1 + Mathf.Sin(t + p.z * 7) * .022f * speed;
        float q = Mathf.Clamp01((-.18f - source.z) / .32f);
        if (q > 0)
        {
            float u = Mathf.Pow(q, 1.65f), w = 1 - u;
            var a = new Vector3(0, 0, -.18f); Vector3 b = properties.GetVector("_Tail1"), c = properties.GetVector("_Tail2"), d = properties.GetVector("_Tail3");
            var center = w * w * w * a + 3 * w * w * u * b + 3 * w * u * u * c + u * u * u * d;
            var tangent = (3 * w * w * (b - a) + 6 * w * u * (c - b) + 3 * u * u * (d - c) + new Vector3(0, 0, -.001f)).normalized;
            var side = new Vector3(-tangent.z, 0, tangent.x).normalized;
            float taper = Mathf.Pow(Mathf.Max(.001f, 1 - q), .60f);
            float wave = (Mathf.Sin(u * 9 - t * 1.8f) * (.028f + speed * .065f) + Mathf.Sin(u * 15 - t * 1.2f) * .018f) * u * u;
            p = center + side * (p.x * taper + wave) + new Vector3(0, p.y * taper, 0);
        }
        return p;
    }
    void CheckPointerOwnership()
    {
        var pointer = new MovementPointer();
        pointer.Apply(new MovementPointer.Frame { contacts = new[] { Contact(1, new Vector2(.5f, .5f), TouchPhase.Began, true) } });
        Require(!pointer.Active, "UI contact never acquires movement/camera ownership");
        pointer.Apply(new MovementPointer.Frame { contacts = new[] { Contact(2, new Vector2(.4f, .4f), TouchPhase.Began) } });
        Require(pointer.Active && pointer.Began && pointer.Owner == 2, "first accepted movement finger owns input");
        pointer.Apply(new MovementPointer.Frame { contacts = new[] { Contact(3, new Vector2(.8f, .2f), TouchPhase.Began), Contact(2, new Vector2(.4f, .4f), TouchPhase.Stationary) } });
        Require(pointer.Active && pointer.Owner == 2 && !pointer.Began, "secondary finger and touch-array order cannot steal ownership");
        pointer.Apply(new MovementPointer.Frame { contacts = new[] { Contact(3, new Vector2(.8f, .2f), TouchPhase.Stationary), Contact(2, new Vector2(.4f, .4f), TouchPhase.Canceled) } });
        Require(!pointer.Active, "owner cancellation ends input even when a second finger remains held");
        pointer.Apply(new MovementPointer.Frame { contacts = new[] { Contact(3, new Vector2(.8f, .2f), TouchPhase.Stationary) } });
        Require(!pointer.Active, "held secondary finger needs a fresh begin after cancellation");
    }
    IEnumerator Visitor()
    {
        Screen.SetResolution(720, 1280, false); yield return Frames(5); yield return Fresh();
        Set(game, "npcMotionPreview", true);
        var existing = Get(game, "npc") as MonoBehaviour;
        if (existing) { Call(existing, "Retire"); Set(game, "npc", null); }
        yield return new WaitForSecondsRealtime(.8f);
        game.StageMotion("npc_dark");
        var visitor = Get(game, "npc") as MonoBehaviour;
        Require(visitor, "production visitor claims its own pooled diamond");
        var type = visitor.GetType();
        Func<string, object> property = name => type.GetProperty(name).GetValue(visitor);
        var npcHead = (Transform)property("Head");
        var initial = view.WorldToViewportPoint(npcHead.position);
        Require((bool)property("EnteredFromOffscreen") && (initial.x < 0 || initial.x > 1 || initial.y < 0 || initial.y > 1), "visitor head begins physically outside the screen");
        game.enabled = false; // Isolate independent visitor callbacks from timer decrement, as the existing gameplay fixture does.
        int score = BGRun.Score, coins = BGRun.Coins; float timer = (float)Get(game, "timeLeft");
        bool approachShot = false, loopShot = false, leaveShot = false, captured = false, departed = false;
        double end = Now + 19;
        while (visitor && Now < end)
        {
            yield return new WaitForEndOfFrame();
            if (!visitor) break;
            string phase = (string)property("FlightPhase");
            var p = view.WorldToViewportPoint(npcHead.position);
            bool visible = (bool)property("IsVisible") && p.x > .02f && p.x < .98f && p.y > .02f && p.y < .98f;
            bool guard = (bool)property("GuardPassed");
            Require(!(bool)property("IsVisible") || guard, "every rendered visitor pose passes the original swept geometry guard");
            if (visible && phase == "Approach") { report.visibleApproachFrames++; if (!approachShot) { approachShot = true; yield return Shot("visitor_approach"); } }
            if (visible && phase == "Loop") { report.visibleLoopFrames++; if (!loopShot && (float)property("LoopRadians") > 2.5f) { loopShot = true; yield return Shot("visitor_loop"); } }
            if (phase == "Leave")
            {
                captured |= (int)property("CapturedCount") == 1;
                if (visible) { report.visibleExitFrames++; if (!leaveShot) { leaveShot = true; yield return Shot("visitor_depart"); } }
                if (p.x < 0 || p.x > 1 || p.y < 0 || p.y > 1) departed = true;
            }
            report.samples.Add(new Sample { phase = "visitor", npcPhase = phase, realtime = (float)Now, x = p.x, y = p.y, depth = p.z,
                guard = guard, approach = (float)property("ApproachTravel"), orbit = (float)property("LoopRadians") });
        }
        Require(report.visibleApproachFrames >= 6 && approachShot, "visitor visibly approaches from the screen edge before orbiting");
        Require(report.visibleLoopFrames >= 12 && loopShot && captured, "visitor swirls around and captures exactly its own diamond");
        Require(report.visibleExitFrames >= 4 && leaveShot && departed && !visitor, "visitor visibly departs and fully retires offscreen");
        Require(BGRun.Score == score && BGRun.Coins == coins && Mathf.Abs((float)Get(game, "timeLeft") - timer) < .00001f,
            "complete visitor approach/capture/exit is independent of player score coins and time");
        game.enabled = true;
    }
}
#endif
