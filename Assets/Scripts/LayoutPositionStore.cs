using UnityEngine;

/// <summary>
/// OreUI 布局位置本地存档（PlayerPrefs），下次进入自动还原。
/// 存的是 localPosition，避免父节点变化后世界坐标错位。
/// </summary>
public static class LayoutPositionStore
{
    // v4：强制键含层级路径，废弃 v3 里多组共用「Oreui」导致重叠的存档
    private const string Prefix = "OreUI.Layout.v4.";
    private const string OreuiVisibleKey = Prefix + "OreuiVisible";
    private const float MaxLocalDistanceFromScene = 80f;

    /// <summary>读取 OreUI 贴图是否显示；无存档时返回 defaultVisible。</summary>
    public static bool LoadOreuiVisible(bool defaultVisible = true)
    {
        if (!PlayerPrefs.HasKey(OreuiVisibleKey))
            return defaultVisible;
        return PlayerPrefs.GetInt(OreuiVisibleKey, defaultVisible ? 1 : 0) != 0;
    }

    /// <summary>保存 OreUI 贴图显示状态（跨 Play 模式延续）。</summary>
    public static void SaveOreuiVisible(bool visible)
    {
        PlayerPrefs.SetInt(OreuiVisibleKey, visible ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static bool TryLoad(string key, Transform target, Vector3 sceneLocalPosition)
    {
        if (target == null || string.IsNullOrWhiteSpace(key))
            return false;

        string k = Prefix + key.Trim();
        if (!PlayerPrefs.HasKey(k + ".x"))
            return false;

        Vector3 local = new Vector3(
            PlayerPrefs.GetFloat(k + ".x"),
            PlayerPrefs.GetFloat(k + ".y"),
            PlayerPrefs.GetFloat(k + ".z"));

        if (!IsFinite(local) ||
            (local - sceneLocalPosition).sqrMagnitude >
            MaxLocalDistanceFromScene * MaxLocalDistanceFromScene)
        {
            Delete(key);
            return false;
        }

        target.localPosition = local;
        return true;
    }

    public static void Save(string key, Transform target)
    {
        if (target == null || string.IsNullOrWhiteSpace(key))
            return;

        Vector3 local = target.localPosition;
        if (!IsFinite(local))
            return;

        string k = Prefix + key.Trim();
        PlayerPrefs.SetFloat(k + ".x", local.x);
        PlayerPrefs.SetFloat(k + ".y", local.y);
        PlayerPrefs.SetFloat(k + ".z", local.z);
        PlayerPrefs.Save();
    }

    public static void Delete(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        string k = Prefix + key.Trim();
        PlayerPrefs.DeleteKey(k + ".x");
        PlayerPrefs.DeleteKey(k + ".y");
        PlayerPrefs.DeleteKey(k + ".z");
        PlayerPrefs.Save();
    }

    private static bool IsFinite(Vector3 v) =>
        !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
          float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
}
