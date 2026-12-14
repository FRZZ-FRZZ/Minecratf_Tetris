/// <summary>统一 tick 输入缓冲：Update 采样，SimTick 消费（避免 FixedUpdate 漏键）。</summary>
public class GameplayInputBuffer
{
    public bool MoveLeftPressed;
    public bool MoveRightPressed;
    public bool RotateCwPressed;
    public bool RotateCcwPressed;
    public bool HardDropPressed;
    public bool StartPressed;
    public bool RestartPressed;

    public void ClearOneShots()
    {
        MoveLeftPressed = false;
        MoveRightPressed = false;
        RotateCwPressed = false;
        RotateCcwPressed = false;
        HardDropPressed = false;
        StartPressed = false;
        RestartPressed = false;
    }
}
