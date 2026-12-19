using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// Render-frame follow spring with a complete visible-character envelope. Only
/// the camera moves: authored geometry, gameplay positions and FOV stay intact.
[DefaultExecutionOrder(9000)]
public sealed class FingerAwareFollow : MonoBehaviour
{
    const float Margin = .055f;
    public Transform Target;
    public Vector3 BaseOffset;
    public float BodyRadius = 1.15f;
    public Transform[] FramingPoints; // Compatibility fallback before geometry is configured.
    public float SpineRadius = .65f;
    public bool MotionAllowed = true;
    public Func<Bounds> DeformationBounds;
    public bool PointerOwned { get; private set; }
    public Vector2 PointerPosition { get; private set; }
    public Vector2 FramingAnchor { get; private set; } = new Vector2(.5f, .5f);
    public float Acceleration { get; private set; }
    public float FollowSeconds { get; private set; }
    public Vector3 FollowVelocity => cameraVelocity;
    public int GeometryPointCount => corners.Count;
    public int GeometryRendererCount => renderers.Length;
    public int SkinnedBoneEnvelopeCount { get; private set; }
    public float LateralFollowLag { get; private set; }
    public float FittedDepth => fittedDepth;
    public float MinimumFramingDepth => view && Target ? RequiredDepth(FramingAnchor) : 0f;
    readonly List<Vector3> corners = new List<Vector3>(256);
    Renderer[] renderers = Array.Empty<Renderer>();
    readonly Dictionary<SkinnedMeshRenderer, SkinEnvelope> skins = new Dictionary<SkinnedMeshRenderer, SkinEnvelope>();
    Camera view;
    Vector3 cameraVelocity, lastTarget, measuredVelocity;
    Vector2 anchorVelocity;
    bool initialized;
    float fittedDepth, depthVelocity, releaseAfter;

    public void SetGeometry(IEnumerable<Renderer> source)
    {
        var unique = new HashSet<Renderer>();
        if (source != null) foreach (var renderer in source)
            if (renderer && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) unique.Add(renderer);
        renderers = new Renderer[unique.Count]; unique.CopyTo(renderers);
        skins.Clear(); SkinnedBoneEnvelopeCount = 0;
        foreach (var renderer in renderers) if (renderer is SkinnedMeshRenderer skin)
        {
            var envelope = new SkinEnvelope(skin); skins.Add(skin, envelope);
            SkinnedBoneEnvelopeCount += envelope.Count;
        }
    }
    public void SetPointer(bool owned, Vector2 screenPosition)
    {
        PointerOwned = owned; PointerPosition = screenPosition;
    }
    public void ResetFollow(bool snap)
    {
        view = GetComponent<Camera>(); initialized = Target && view;
        var safety = GetComponent<FingerAwareFollowSafety>();
        if (!safety) safety = gameObject.AddComponent<FingerAwareFollowSafety>();
        safety.Owner = this;
        cameraVelocity = measuredVelocity = Vector3.zero; anchorVelocity = Vector2.zero;
        FramingAnchor = new Vector2(.5f, .5f); Acceleration = 0;
        fittedDepth = BaseDepth; depthVelocity = 0; releaseAfter = Time.unscaledTime + .8f;
        PointerOwned = false;
        if (!initialized) return;
        lastTarget = Target.position;
        if (snap) transform.position = Target.position + BaseOffset;
        CaptureGeometry(); KeepGeometryVisible();
    }
    float BaseDepth => Mathf.Max(.2f, Vector3.Dot(-BaseOffset, transform.forward));
    void LateUpdate()
    {
        if (!Target) return;
        if (!initialized) ResetFollow(false);
        if (!view) return;
        CaptureGeometry();
        if (!MotionAllowed)
        {
            lastTarget = Target.position; measuredVelocity = cameraVelocity = Vector3.zero; PointerOwned = false;
            KeepGeometryVisible(); return;
        }
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, .0001f, .1f);
        var velocity = (Target.position - lastTarget) / dt;
        float acceleration = (velocity - measuredVelocity).magnitude / dt;
        Acceleration = Mathf.Lerp(Acceleration, Mathf.Min(40f, acceleration), 1f - Mathf.Exp(-dt * 4f));
        measuredVelocity = Vector3.Lerp(measuredVelocity, velocity, 1f - Mathf.Exp(-dt * 8f)); lastTarget = Target.position;
        FollowSeconds = .19f + .075f * Mathf.Clamp01(Acceleration / 16f);
        var wantedAnchor = PointerOwned ? AvoidFinger(PointerPosition, view.pixelRect) : new Vector2(.5f, .5f);
        FramingAnchor = Vector2.SmoothDamp(FramingAnchor, wantedAnchor, ref anchorVelocity, .19f, Mathf.Infinity, dt);
        float needed = RequiredDepth(FramingAnchor);
        if (needed > fittedDepth)
        {
            // Outward movement is immediate only when safety requires it. A small
            // reserve and a hold spanning a complete wingbeat prevent zoom pumping.
            fittedDepth = needed * 1.04f; depthVelocity = 0; releaseAfter = Time.unscaledTime + .95f;
        }
        else if (needed > fittedDepth * .96f) releaseAfter = Time.unscaledTime + .95f;
        else if (Time.unscaledTime > releaseAfter)
            fittedDepth = Mathf.Max(needed, Mathf.SmoothDamp(fittedDepth, needed * 1.025f, ref depthVelocity, 1.25f, Mathf.Infinity, dt));
        var desired = PositionFor(FramingAnchor, fittedDepth);
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref cameraVelocity, FollowSeconds, Mathf.Infinity, dt);
        KeepGeometryVisible();
        LateralFollowLag = Vector3.ProjectOnPlane(transform.position - desired, transform.forward).magnitude;
    }
    public static Vector2 AvoidFinger(Vector2 pointer, Rect pixels)
    {
        if (pixels.width < 1 || pixels.height < 1) return new Vector2(.5f, .5f);
        float aspect = pixels.width / pixels.height;
        var p = new Vector2((pointer.x - pixels.x) / pixels.width, (pointer.y - pixels.y) / pixels.height);
        var away = new Vector2((.5f - p.x) * aspect, .5f - p.y);
        float shortSide = Mathf.Min(1f, aspect), distance = away.magnitude;
        float radius = .28f * shortSide;
        if (distance >= radius) return new Vector2(.5f, .5f);
        var direction = distance > .025f * shortSide ? away / distance : Vector2.up;
        float push = Mathf.Min(.20f * shortSide, radius - distance);
        return new Vector2(Mathf.Clamp(.5f + direction.x * push / aspect, .30f, .70f),
            Mathf.Clamp(.5f + direction.y * push, .30f, .70f));
    }
    void CaptureGeometry()
    {
        corners.Clear();
        foreach (var renderer in renderers)
            if (renderer && renderer.enabled && renderer.gameObject.activeInHierarchy)
            {
                // Retain the imported box for Unity's culling admission, but
                // never treat it as the complete independently posed skin.
                AddBounds(renderer.bounds);
                if (renderer is SkinnedMeshRenderer skin) skins[skin].Capture(corners);
            }
        if (DeformationBounds != null) AddBounds(DeformationBounds());
        if (corners.Count == 0)
        {
            AddBounds(new Bounds(Target.position, Vector3.one * BodyRadius * 2f));
            if (FramingPoints != null) foreach (var point in FramingPoints)
                if (point) AddBounds(new Bounds(point.position, Vector3.one * SpineRadius * 2f));
        }
    }
    void AddBounds(Bounds bounds)
    {
        for (int i = 0; i < 8; i++) corners.Add(bounds.center + Vector3.Scale(bounds.extents,
            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
    }
    float RequiredDepth(Vector2 anchor)
    {
        float needed = BaseDepth;
        if (view.orthographic) return needed;
        float ky = 2f * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f), kx = ky * view.aspect;
        var right = transform.right; var up = transform.up; var forward = transform.forward;
        foreach (var corner in corners)
        {
            var relative = corner - Target.position;
            float x = Vector3.Dot(relative, right) / kx, y = Vector3.Dot(relative, up) / ky, z = Vector3.Dot(relative, forward);
            needed = Mathf.Max(needed, view.nearClipPlane + .1f - z);
            needed = Mathf.Max(needed, ((Margin - .5f) * z - x) / (anchor.x - Margin));
            needed = Mathf.Max(needed, ((.5f - (1f - Margin)) * z + x) / ((1f - Margin) - anchor.x));
            needed = Mathf.Max(needed, ((Margin - .5f) * z - y) / (anchor.y - Margin));
            needed = Mathf.Max(needed, ((.5f - (1f - Margin)) * z + y) / ((1f - Margin) - anchor.y));
        }
        return needed;
    }
    Vector3 PositionFor(Vector2 anchor, float depth)
    {
        float height = view.orthographic ? view.orthographicSize * 2f : 2f * depth * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
        return Target.position - transform.forward * depth - transform.right * ((anchor.x - .5f) * height * view.aspect)
            - transform.up * ((anchor.y - .5f) * height);
    }
    void KeepGeometryVisible()
    {
        if (!view || !Target || corners.Count == 0) return;
        if (TryGeometryViewportBounds(out var bounds) && bounds.xMin >= Margin - .001f && bounds.xMax <= 1f - Margin + .001f &&
            bounds.yMin >= Margin - .001f && bounds.yMax <= 1f - Margin + .001f) return;
        var p = view.WorldToViewportPoint(Target.position);
        var anchor = p.z > .05f ? new Vector2(Mathf.Clamp(p.x, .2f, .8f), Mathf.Clamp(p.y, .2f, .8f)) : FramingAnchor;
        if (view.orthographic)
        {
            float needed = view.orthographicSize;
            foreach (var corner in corners)
            {
                var relative = corner - Target.position;
                float x = Vector3.Dot(relative, transform.right) / view.aspect, y = Vector3.Dot(relative, transform.up);
                needed = Mathf.Max(needed, -x / (2f * (anchor.x - Margin)), x / (2f * (1f - Margin - anchor.x)),
                    -y / (2f * (anchor.y - Margin)), y / (2f * (1f - Margin - anchor.y)));
            }
            view.orthographicSize = needed * 1.025f;
        }
        float depth = RequiredDepth(anchor) * 1.025f;
        if (p.z > 0) depth = Mathf.Max(depth, p.z);
        transform.position = PositionFor(anchor, depth);
        fittedDepth = Mathf.Max(fittedDepth, depth); depthVelocity = 0; releaseAfter = Time.unscaledTime + .95f;
        // Preserve lateral follow lag and thumb framing; discard only momentum
        // which would immediately drive the camera back through the envelope.
        cameraVelocity -= Vector3.Project(cameraVelocity, transform.forward);
    }
    public bool TryGeometryViewportBounds(out Rect bounds)
    {
        bounds = default; bool first = true;
        if (!view) return false;
        foreach (var corner in corners)
        {
            var p = view.WorldToViewportPoint(corner);
            if (p.z <= .01f || !float.IsFinite(p.x) || !float.IsFinite(p.y)) return false;
            if (first) { bounds = new Rect(p, Vector2.zero); first = false; }
            else bounds = Rect.MinMaxRect(Mathf.Min(bounds.xMin, p.x), Mathf.Min(bounds.yMin, p.y), Mathf.Max(bounds.xMax, p.x), Mathf.Max(bounds.yMax, p.y));
        }
        return !first;
    }
    internal void EnforceAfterShake()
    {
        // BGShake has already applied its own offset/roll. Preserve that rotation
        // and its bookkeeping; only add the minimum required visibility correction.
        // BGShakePre will remove its own offset next frame, leaving this correction
        // as ordinary spring state instead of accumulating or cancelling shake.
        if (initialized && Target && view) KeepGeometryVisible();
    }
    sealed class SkinEnvelope
    {
        readonly Transform[] bones;
        readonly Bounds[] local;
        readonly bool[] used;
        public int Count { get; private set; }
        public SkinEnvelope(SkinnedMeshRenderer renderer)
        {
            var mesh = renderer.sharedMesh; bones = renderer.bones;
            if (!mesh || !mesh.isReadable || mesh.blendShapeCount != 0)
                throw new InvalidOperationException("Camera requires the original readable blend-shape-free skin: " + renderer.name);
            var vertices = mesh.vertices; var weights = mesh.boneWeights; var bind = mesh.bindposes;
            if (vertices.Length == 0 || weights.Length != vertices.Length || bones.Length != bind.Length || bind.Length == 0)
                throw new InvalidOperationException("Incomplete camera skin vertex/weight/bone/bind-pose correspondence: " + renderer.name);
            local = new Bounds[bind.Length]; used = new bool[bind.Length];
            for (int i = 0; i < bind.Length; i++)
            {
                if (!bones[i]) throw new InvalidOperationException("Missing camera skin bone: " + renderer.name);
                for (int j = 0; j < 16; j++) if (!float.IsFinite(bind[i][j])) throw new InvalidOperationException("Nonfinite camera bind pose");
            }
            for (int v = 0; v < vertices.Length; v++)
            {
                if (!float.IsFinite(vertices[v].sqrMagnitude)) throw new InvalidOperationException("Nonfinite camera mesh position");
                var weight = weights[v]; float sum = weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3;
                if (!float.IsFinite(sum) || Mathf.Abs(sum - 1f) > .0001f) throw new InvalidOperationException("Unnormalized original camera skin weights");
                for (int influence = 0; influence < 4; influence++)
                {
                    float amount = influence == 0 ? weight.weight0 : influence == 1 ? weight.weight1 : influence == 2 ? weight.weight2 : weight.weight3;
                    if (!float.IsFinite(amount) || amount < 0) throw new InvalidOperationException("Invalid camera skin weight");
                    if (amount == 0) continue;
                    int bone = influence == 0 ? weight.boneIndex0 : influence == 1 ? weight.boneIndex1 : influence == 2 ? weight.boneIndex2 : weight.boneIndex3;
                    if (bone < 0 || bone >= bind.Length) throw new InvalidOperationException("Camera skin influence references missing bone");
                    var point = bind[bone].MultiplyPoint3x4(vertices[v]);
                    if (!used[bone]) { used[bone] = true; Count++; local[bone] = new Bounds(point, Vector3.zero); }
                    else local[bone].Encapsulate(point);
                }
            }
            for (int bone = 0; bone < local.Length; bone++) if (used[bone]) local[bone].Expand(.001f);
        }
        public void Capture(List<Vector3> corners)
        {
            for (int bone = 0; bone < local.Length; bone++)
            {
                if (!used[bone]) continue;
                var matrix = bones[bone].localToWorldMatrix; var bounds = local[bone];
                for (int i = 0; i < 8; i++) corners.Add(matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            }
        }
    }
}

[DefaultExecutionOrder(15000)]
sealed class FingerAwareFollowSafety : MonoBehaviour
{
    internal FingerAwareFollow Owner;
    void LateUpdate() { if (Owner && Owner.enabled) Owner.EnforceAfterShake(); }
}

/// First accepted movement contact retains ownership until release/cancel. UI
/// contacts and secondary fingers (including dash) never replace that owner.
public sealed class MovementPointer
{
    public struct Contact
    {
        public int id;
        public Vector2 position;
        public TouchPhase phase;
        public bool overUi;
    }
    public struct Frame
    {
        public Contact[] contacts;
        public Vector2 mouse;
        public bool mouseDown, mouseBegan, mouseOverUi;
    }
#if UNITY_STANDALONE_WIN && DEVELOPMENT_BUILD && !UNITY_EDITOR
    internal static Func<Frame> ReviewFrame;
#endif
    int owner = int.MinValue;
    public bool Active { get; private set; }
    public bool Began { get; private set; }
    public Vector2 Position { get; private set; }
    public int Owner => owner;
    public int SecondaryBeganCount { get; private set; }
    public void Clear() { owner = int.MinValue; Active = Began = false; SecondaryBeganCount = 0; }
    public void Read()
    {
#if UNITY_STANDALONE_WIN && DEVELOPMENT_BUILD && !UNITY_EDITOR
        if (ReviewFrame != null) { Apply(ReviewFrame()); return; }
#endif
        var frame = new Frame { mouse = Input.mousePosition, mouseDown = Input.GetMouseButton(0), mouseBegan = Input.GetMouseButtonDown(0),
            mouseOverUi = EventSystem.current && EventSystem.current.IsPointerOverGameObject() };
        // No steady-state contact-array allocations on a phone.
        SecondaryBeganCount = 0;
        ReadNative(frame);
        if (Active) for (int i = 0; i < Input.touchCount; i++)
        {
            var contact = Input.GetTouch(i);
            if (contact.fingerId != owner && contact.phase == TouchPhase.Began &&
                !(EventSystem.current && EventSystem.current.IsPointerOverGameObject(contact.fingerId))) SecondaryBeganCount++;
        }
    }
    void ReadNative(Frame mouse)
    {
        Began = false;
        if (owner >= 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.fingerId != owner) continue;
                Hold(new Contact { id = t.fingerId, position = t.position, phase = t.phase }); return;
            }
            Clear(); return;
        }
        if (owner == -1) { Mouse(mouse); return; }
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            if (t.phase != TouchPhase.Began || EventSystem.current && EventSystem.current.IsPointerOverGameObject(t.fingerId)) continue;
            owner = t.fingerId; Began = true; Hold(new Contact { id = t.fingerId, position = t.position, phase = t.phase }); return;
        }
        if (Input.touchCount == 0) Mouse(mouse);
    }
    public void Apply(Frame frame)
    {
        SecondaryBeganCount = 0;
        ApplyCore(frame);
        if (Active && frame.contacts != null) foreach (var contact in frame.contacts)
            if (contact.id != owner && contact.phase == TouchPhase.Began && !contact.overUi) SecondaryBeganCount++;
    }
    void ApplyCore(Frame frame)
    {
        Began = false;
        if (owner >= 0)
        {
            if (frame.contacts != null) foreach (var t in frame.contacts) if (t.id == owner) { Hold(t); return; }
            Clear(); return;
        }
        if (owner == -1) { Mouse(frame); return; }
        if (frame.contacts != null) foreach (var t in frame.contacts)
        {
            if (t.phase != TouchPhase.Began || t.overUi) continue;
            owner = t.id; Began = true; Hold(t); return;
        }
        if (frame.contacts == null || frame.contacts.Length == 0) Mouse(frame);
    }
    void Mouse(Frame frame)
    {
        if (!frame.mouseDown) { Clear(); return; }
        if (owner != -1)
        {
            if (!frame.mouseBegan || frame.mouseOverUi) return;
            owner = -1; Began = true;
        }
        Active = true; Position = frame.mouse;
    }
    void Hold(Contact contact)
    {
        if (contact.phase == TouchPhase.Canceled || contact.phase == TouchPhase.Ended) { Clear(); return; }
        Active = true; Position = contact.position;
    }
}
