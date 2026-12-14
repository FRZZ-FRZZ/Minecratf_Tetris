using UnityEngine;

/// <summary>已激活 TNT 的逻辑状态（位置/速度/引信），不含渲染。</summary>
public sealed class TntPrimedState
{
    public int Id;
    public float GridX;
    public float GridY;
    public float VelX;
    public float VelY;
    public float FuseLeft;
    public bool Settled;
}
