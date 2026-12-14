using UnityEditor;
using UnityEngine;

/// <summary>
/// 雨天湿反光材质动态预览（编辑器内循环刷新 _Time 动画）。
/// </summary>
public sealed class RainWetReflectPreviewWindow : EditorWindow
{
    private const string DefaultMaterialPath = "Assets/Materials/RainWetReflect.mat";

    private Material _material;
    private PreviewRenderUtility _preview;
    private Mesh _quadMesh;
    private Vector2 _drag;
    private float _distance = 2.2f;
    private float _previewReveal = 1f;
    private bool _autoPlayReveal;
    private double _revealAnimStart;
    private float _revealAnimDuration = 0.7f;
    private bool _revealAnimAppear = true;
    private float _noiseScale = 0.15f;

    [MenuItem("Tools/Tetris/雨天湿反光材质预览")]
    public static void Open()
    {
        var window = GetWindow<RainWetReflectPreviewWindow>("湿反光预览");
        window.minSize = new Vector2(360f, 420f);
        window.Show();
    }

    private void OnEnable()
    {
        if (_material == null)
            _material = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);

        SyncNoiseScaleFromMaterial();
        EnsurePreview();
        EditorApplication.update += OnEditorUpdate;
    }

    private void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
        CleanupPreview();
    }

    private void OnEditorUpdate()
    {
        if (_autoPlayReveal && _material != null)
        {
            float t = (float)((EditorApplication.timeSinceStartup - _revealAnimStart) / Mathf.Max(0.01f, _revealAnimDuration));
            if (_revealAnimAppear)
                _previewReveal = Mathf.Clamp01(t);
            else
                _previewReveal = Mathf.Clamp01(1f - t);

            if (t >= 1f)
                _autoPlayReveal = false;

            _material.SetFloat("_RevealProgress", _previewReveal);
        }

        Repaint();
    }

    private void OnGUI()
    {
        EditorGUI.BeginChangeCheck();
        _material = (Material)EditorGUILayout.ObjectField("预览材质", _material, typeof(Material), false);
        if (EditorGUI.EndChangeCheck())
            SyncNoiseScaleFromMaterial();

        using (new EditorGUI.DisabledScope(_material == null))
        {
            if (GUILayout.Button("重新加载默认材质"))
            {
                _material = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
                SyncNoiseScaleFromMaterial();
            }
        }

        EditorGUILayout.HelpBox(
            "可预览滚动反光与噪波显现。拖动「显现进度」或点播放按钮。",
            MessageType.Info);

        using (new EditorGUI.DisabledScope(_material == null))
        {
            EditorGUI.BeginChangeCheck();
            _previewReveal = EditorGUILayout.Slider("显现进度", _previewReveal, 0f, 1f);
            _revealAnimDuration = EditorGUILayout.Slider("显现时长", _revealAnimDuration, 0.1f, 3f);
            _noiseScale = EditorGUILayout.Slider("噪波缩放大小", _noiseScale, 0.01f, 8f);
            if (EditorGUI.EndChangeCheck() && _material != null)
            {
                _autoPlayReveal = false;
                _material.SetFloat("_RevealProgress", _previewReveal);
                _material.SetFloat("_NoiseScale", _noiseScale);
                // 预览是单张四边形，格数设为 1，避免按棋盘格数 frac/密度铺成网格
                _material.SetVector("_BoardCells", new Vector4(1f, 1f, 0f, 0f));
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("播放噪波出现"))
                StartRevealAnim(appear: true);
            if (GUILayout.Button("播放噪波消失"))
                StartRevealAnim(appear: false);
            EditorGUILayout.EndHorizontal();
        }

        Rect previewRect = GUILayoutUtility.GetRect(10f, 10f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        DrawPreview(previewRect);

        EditorGUILayout.Space(4f);
        _distance = EditorGUILayout.Slider("预览距离", _distance, 1.2f, 5f);
    }

    private void StartRevealAnim(bool appear)
    {
        if (_material == null)
            return;

        _revealAnimAppear = appear;
        _previewReveal = appear ? 0f : 1f;
        _material.SetFloat("_RevealProgress", _previewReveal);
        _material.SetFloat("_NoiseScale", _noiseScale);
        _material.SetVector("_BoardCells", new Vector4(1f, 1f, 0f, 0f));
        _material.SetFloat("_Seed", Random.value);
        _revealAnimStart = EditorApplication.timeSinceStartup;
        _autoPlayReveal = true;
    }

    private void SyncNoiseScaleFromMaterial()
    {
        if (_material == null)
            return;
        if (_material.HasProperty("_NoiseScale"))
            _noiseScale = Mathf.Clamp(_material.GetFloat("_NoiseScale"), 0.01f, 8f);
        _material.SetVector("_BoardCells", new Vector4(1f, 1f, 0f, 0f));
    }

    private void DrawPreview(Rect rect)
    {
        if (rect.width < 8f || rect.height < 8f)
            return;

        EnsurePreview();
        if (_preview == null || _material == null || _quadMesh == null)
        {
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f, 1f));
            GUI.Label(rect, "请指定材质", EditorStyles.centeredGreyMiniLabel);
            return;
        }

        // 深色底板，方便看 Additive 反光
        _preview.BeginPreview(rect, GUIStyle.none);
        _preview.camera.transform.position = Quaternion.Euler(new Vector3(-_drag.y, -_drag.x, 0f)) * (Vector3.forward * -_distance);
        _preview.camera.transform.LookAt(Vector3.zero);
        _preview.camera.nearClipPlane = 0.1f;
        _preview.camera.farClipPlane = 20f;
        _preview.camera.clearFlags = CameraClearFlags.SolidColor;
        _preview.camera.backgroundColor = new Color(0.12f, 0.14f, 0.18f, 1f);

        // 底层方块色（模拟锁定格）
        var baseMat = GetBaseBlockMaterial();
        _preview.DrawMesh(_quadMesh, Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * 1.05f), baseMat, 0);
        // 反光层
        _preview.DrawMesh(_quadMesh, Matrix4x4.identity, _material, 0);

        _preview.camera.Render();
        Texture result = _preview.EndPreview();
        GUI.DrawTexture(rect, result, ScaleMode.StretchToFill, false);

        // 拖拽旋转
        int controlId = GUIUtility.GetControlID(FocusType.Passive);
        Event e = Event.current;
        switch (e.GetTypeForControl(controlId))
        {
            case EventType.MouseDown:
                if (rect.Contains(e.mousePosition) && e.button == 0)
                {
                    GUIUtility.hotControl = controlId;
                    e.Use();
                }
                break;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl == controlId)
                {
                    _drag += e.delta;
                    e.Use();
                    Repaint();
                }
                break;
            case EventType.MouseUp:
                if (GUIUtility.hotControl == controlId)
                {
                    GUIUtility.hotControl = 0;
                    e.Use();
                }
                break;
        }
    }

    private static Material _baseBlockMat;

    private static Material GetBaseBlockMaterial()
    {
        if (_baseBlockMat != null)
            return _baseBlockMat;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");
        _baseBlockMat = new Material(shader != null ? shader : Shader.Find("Hidden/InternalErrorShader"));
        _baseBlockMat.color = new Color(0.25f, 0.32f, 0.28f, 1f);
        return _baseBlockMat;
    }

    private void EnsurePreview()
    {
        if (_preview != null && _quadMesh != null)
            return;

        CleanupPreview();
        _preview = new PreviewRenderUtility();
        _preview.cameraFieldOfView = 30f;
        _quadMesh = BuildQuadMesh();
    }

    private void CleanupPreview()
    {
        if (_preview != null)
        {
            _preview.Cleanup();
            _preview = null;
        }

        if (_quadMesh != null)
        {
            DestroyImmediate(_quadMesh);
            _quadMesh = null;
        }
    }

    private static Mesh BuildQuadMesh()
    {
        var mesh = new Mesh { name = "RainWetReflectPreviewQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
