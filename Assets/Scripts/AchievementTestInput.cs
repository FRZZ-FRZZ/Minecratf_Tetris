using UnityEngine;

/// <summary>
/// 成就测试输入：开关启用后，按 0 解锁并弹出、按 9 清除成就表内已获得状态。
/// </summary>
[AddComponentMenu("Tetris/Achievement Test Input")]
public class AchievementTestInput : MonoBehaviour
{
    [Header("测试")]
    [ChineseLabel("启用测试解锁")]
    [SerializeField] private bool enableTestUnlock;

    [ChineseLabel("启用测试清除")]
    [SerializeField] private bool enableTestClear;

    [ChineseLabel("成就系统")]
    [SerializeField] private AchievementSystem achievementSystem;

    [ChineseLabel("测试成就ID")]
    [Tooltip("按 0 强制解锁该 ID；留空或 0 则用成就表第一条")]
    [SerializeField] private string testAchievementId = "Temp";

    private void Awake()
    {
        if (achievementSystem == null)
            achievementSystem = FindObjectOfType<AchievementSystem>();
    }

    private void Update()
    {
        if (achievementSystem == null)
        {
            achievementSystem = FindObjectOfType<AchievementSystem>();
            if (achievementSystem == null)
                return;
        }

        if (enableTestUnlock &&
            (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0)))
        {
            string id = ResolveTestAchievementId();
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogWarning("[AchievementTestInput] 没有可用的测试成就 ID。", this);
                return;
            }

            if (!achievementSystem.DebugForceUnlock(id))
                Debug.Log($"[AchievementTestInput] 未能解锁（可能已解锁）: {id}", this);
            else
                Debug.Log($"[AchievementTestInput] 已强制解锁并写入 txt: {id}", this);
        }

        if (enableTestClear &&
            (Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Keypad9)))
        {
            int cleared = achievementSystem.ClearAllUnlockStates();
            if (cleared <= 0)
                Debug.Log("[AchievementTestInput] 成就表内没有已获得的成就。", this);
            else
                Debug.Log($"[AchievementTestInput] 已清除 {cleared} 条解锁并写回 txt。", this);
        }
    }

    private string ResolveTestAchievementId()
    {
        if (!string.IsNullOrWhiteSpace(testAchievementId) &&
            !string.Equals(testAchievementId.Trim(), "0", System.StringComparison.Ordinal))
            return testAchievementId.Trim();

        var buffer = new System.Collections.Generic.List<AchievementDefinition>(8);
        achievementSystem.CollectAllDefinitions(buffer);
        for (int i = 0; i < buffer.Count; i++)
        {
            if (buffer[i] != null && !string.IsNullOrEmpty(buffer[i].Id))
                return buffer[i].Id;
        }

        return "Temp";
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(testAchievementId) || testAchievementId.Trim() == "0")
            testAchievementId = "Temp";
    }
#endif
}
