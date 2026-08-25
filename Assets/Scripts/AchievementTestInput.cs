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
    [SerializeField] private string testAchievementId = "0";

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
            achievementSystem.TryUnlock(testAchievementId);
        }

        if (enableTestClear &&
            (Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Keypad9)))
        {
            int cleared = achievementSystem.ClearAllUnlockStates();
            if (cleared <= 0)
                Debug.Log("[AchievementTestInput] 成就表内没有已获得的成就。", this);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(testAchievementId))
            testAchievementId = "0";
    }
#endif
}
