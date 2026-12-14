using UnityEditor;
using UnityEngine;

/// <summary>
/// 雨天噪波显现预览：读取 Weather Runtime 上的噪波配置，预览 _RevealProgress 0→1。
/// </summary>
public sealed class RainWetNoisePreviewWindow : EditorWindow
{
    private const string DefaultMaterialPath = "Assets/Materials/RainWetReflect.mat";

    private WeatherRuntime _weather;
    private Material _sourceMaterial;
    private Material _previewMaterial;
    private PreviewRenderUtility _preview;
    private Mesh _quadMesh;
    private Vector2 _drag;
    private float _distance = 2.2f;

    private float _previewReveal = 1f;
    private bool _autoPlay;
    private double _animStart;
    private bool _animAppear = true;

    // 本地可调（默认同步自雨天控制器，可临时改看效果）
    private Texture2D _noiseTex;
    private Vector2 _noiseTiling = Vector2.one;
    private Vector2 _noiseOffset = Vector2.zero;
    private float _noiseScale = 0.15f;
    private float _revealSoftness = 0.12f;
    private float _appearDuration = 0.7f;

    [MenuItem("Tools/Tetris/雨天噪波显现预览")]
    public static void Open()
    {
        var window = GetWindow<RainWetNoisePreviewWindow>("噪波显现预览");
        window.minSize = new Vector2(380f, 520f);
        window.Show();
    }

    private void OnEnable()
    {
        FindWeather();
        PullFromWeather();
        EnsurePreviewMaterial();
        EnsurePreview();
        EditorApplication.update += OnEditorUpdate;
    }

    private void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
        CleanupPreview();
        DestroyPreviewMaterial();
    }

    private void OnEditorUpdate()
    {
        if (_autoPlay && _previewMaterial != null)
        {
            float duration = Mathf.Max(0.01f, _appearDuration);
            float t = (float)((EditorApplication.timeSinceStartup - _animStart) / duration);
            _previewReveal = _animAppear ? Mathf.Clamp01(t) : Mathf.Clamp01(1f - t);
            _previewMaterial.SetFloat("_RevealProgress", _previewReveal);
            if (t >= 1f)
                _autoPlay = false;
        }

        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6f);
        EditorGUI.BeginChangeCheck();
        _weather = (WeatherRuntime)EditorGUILayout.ObjectField(
            "雨天控制器",
            _weather,
            typeof(WeatherRuntime),
            true);
        if (EditorGUI.EndChangeCheck())
            PullFromWeather();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("查找场景中的控制器"))
        {
            FindWeather();
            PullFromWeather();
        }

        if (GUILayout.Button("从控制器同步配置"))
            PullFromWeather();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4f);
        _sourceMaterial = (Material)EditorGUILayout.ObjectField(
            "反光材质模板",
            _sourceMaterial,
            typeof(Material),
            false);

        EditorGUILayout.HelpBox(
            "噪波参数以雨天控制器为准。拖动「显现进度」或点播放，预览时长内 0→1。",
            MessageType.Info);

        EditorGUILayout.LabelField("噪波配置", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        _noiseTex = (Texture2D)EditorGUILayout.ObjectField("噪波纹理", _noiseTex, typeof(Texture2D), false);
        _noiseTiling = EditorGUILayout.Vector2Field("噪波平铺", _noiseTiling);
        _noiseOffset = EditorGUILayout.Vector2Field("噪波偏移", _noiseOffset);
        _noiseScale = EditorGUILayout.Slider("噪波缩放大小", _noiseScale, 0.01f, 8f);
        _revealSoftness = EditorGUILayout.Slider("显现软边", _revealSoftness, 0.001f, 0.5f);
        _appearDuration = EditorGUILayout.Slider("显现时长(秒)", _appearDuration, 0.05f, 5f);
        if (EditorGUI.EndChangeCheck())
            PushToPreviewMaterial();

        if (_weather != null && GUILayout.Button("写回雨天控制器"))
            PushToWeather();

        EditorGUILayout.Space(6f);
        EditorGUI.BeginChangeCheck();
        _previewReveal = EditorGUILayout.Slider("显现进度", _previewReveal, 0f, 1f);
        if (EditorGUI.EndChangeCheck())
        {
            _autoPlay = false;
            if (_previewMaterial != null)
                _previewMaterial.SetFloat("_RevealProgress", _previewReveal);
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("播放噪波出现 (0→1)"))
            StartAnim(appear: true);
        if (GUILayout.Button("播放噪波消失 (1→0)"))
            StartAnim(appear: false);
        EditorGUILayout.EndHorizontal();

        Rect previewRect = GUILayoutUtility.GetRect(
            10f,
            10f,
            GUILayout.ExpandWidth(true),
            GUILayout.ExpandHeight(true));
        DrawPreview(previewRect);

        EditorGUILayout.Space(4f);
        _distance = EditorGUILayout.Slider("预览距离", _distance, 1.2f, 5f);
    }

    private void FindWeather()
    {
        if (_weather == null)
            _weather = FindObjectOfType<WeatherRuntime>();
    }

    private void PullFromWeather()
    {
        if (_weather == null)
        {
            if (_sourceMaterial == null)
                _sourceMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
            RebuildPreviewMaterial();
            return;
        }

        _sourceMaterial = _weather.WetReflectMaterial;
        if (_sourceMaterial == null)
            _sourceMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);

        _noiseTex = _weather.WetNoiseTexture;
        _noiseTiling = _weather.WetNoiseTiling;
        _noiseOffset = _weather.WetNoiseOffset;
        _noiseScale = _weather.WetNoiseScale;
        _revealSoftness = _weather.WetRevealSoftness;
        _appearDuration = _weather.WetAppearDuration;

        RebuildPreviewMaterial();
    }

    private void PushToWeather()
    {
        if (_weather == null)
            return;

        Undo.RecordObject(_weather, "噪波预览写回控制器");
        SerializedObject so = new SerializedObject(_weather);
        so.FindProperty("wetNoiseTexture").objectReferenceValue = _noiseTex;
        so.FindProperty("wetNoiseTiling").vector2Value = _noiseTiling;
        so.FindProperty("wetNoiseOffset").vector2Value = _noiseOffset;
        so.FindProperty("wetNoiseScale").floatValue = _noiseScale;
        so.FindProperty("wetRevealSoftness").floatValue = _revealSoftness;
        so.FindProperty("wetAppearDuration").floatValue = _appearDuration;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(_weather);
    }

    private void PushToPreviewMaterial()
    {
        EnsurePreviewMaterial();
        if (_previewMaterial == null)
            return;

        if (_noiseTex != null)
            _previewMaterial.SetTexture("_NoiseTex", _noiseTex);
        _previewMaterial.SetTextureScale("_NoiseTex", _noiseTiling);
        _previewMaterial.SetTextureOffset("_NoiseTex", _noiseOffset);
        _previewMaterial.SetFloat("_NoiseScale", Mathf.Max(0.01f, _noiseScale));
        _previewMaterial.SetFloat("_RevealSoftness", Mathf.Clamp(_revealSoftness, 0.001f, 0.5f));
        _previewMaterial.SetFloat("_RevealProgress", _previewReveal);
        _previewMaterial.SetVector("_BoardCells", new Vector4(1f, 1f, 0f, 0f));
    }

    private void StartAnim(bool appear)
    {
        EnsurePreviewMaterial();
        if (_previewMaterial == null)
            return;

        _animAppear = appear;
        _previewReveal = appear ? 0f : 1f;
        _previewMaterial.SetFloat("_RevealProgress", _previewReveal);
        _previewMaterial.SetFloat("_Seed", Random.value);
        _animStart = EditorApplication.timeSinceStartup;
        _autoPlay = true;
    }

    private void EnsurePreviewMaterial()
    {
        if (_previewMaterial != null)
            return;
        RebuildPreviewMaterial();
    }

    private void RebuildPreviewMaterial()
    {
        DestroyPreviewMaterial();
        Material src = _sourceMaterial;
        if (src == null)
            src = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
        if (src == null)
            return;

        _previewMaterial = new Material(src) { name = src.name + " NoisePreview" };
        PushToPreviewMaterial();
    }

    private void DestroyPreviewMaterial()
    {
        if (_previewMaterial == null)
            return;
        DestroyImmediate(_previewMaterial);
        _previewMaterial = null;
    }

    private void DrawPreview(Rect rect)
    {
        if (rect.width < 8f || rect.height < 8f)
            return;

        EnsurePreview();
        EnsurePreviewMaterial();
        if (_preview == null || _previewMaterial == null || _quadMesh == null)
        {
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f, 1f));
            GUI.Label(rect, "请指定反光材质", EditorStyles.centeredGreyMiniLabel);
            return;
        }

        _preview.BeginPreview(rect, GUIStyle.none);
        _preview.camera.transform.position =
            Quaternion.Euler(new Vector3(-_drag.y, -_drag.x, 0f)) * (Vector3.forward * -_distance);
        _preview.camera.transform.LookAt(Vector3.zero);
        _preview.camera.nearClipPlane = 0.1f;
        _preview.camera.farClipPlane = 20f;
        _preview.camera.clearFlags = CameraClearFlags.SolidColor;
        _preview.camera.backgroundColor = new Color(0.12f, 0.14f, 0.18f, 1f);

        var baseMat = GetBaseBlockMaterial();
        _preview.DrawMesh(
            _quadMesh,
            Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * 1.05f),
            baseMat,
            0);
        _preview.DrawMesh(_quadMesh, Matrix4x4.identity, _previewMaterial, 0);

        _preview.camera.Render();
        Texture result = _preview.EndPreview();
        GUI.DrawTexture(rect, result, ScaleMode.StretchToFill, false);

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
        var mesh = new Mesh { name = "RainWetNoisePreviewQuad" };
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
