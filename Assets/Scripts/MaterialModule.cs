using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 材质模块：在场景中引用一个材质形状库资源。
/// 特殊效果由形状库上的 PieceEffect 配置，不在本组件里写死。
/// </summary>
[AddComponentMenu("Tetris/材质模块")]
public class MaterialModule : MonoBehaviour
{
    [ChineseLabel("形状库资源")]
    [SerializeField] private PieceShapeLibrary shapeLibrary;

    public PieceShapeLibrary ShapeLibrary => shapeLibrary;

    public string EffectId =>
        shapeLibrary != null ? shapeLibrary.EffectId : PieceShape.EffectNone;

    public virtual void EnsureReady()
    {
        if (shapeLibrary != null)
            shapeLibrary.EnsureLoaded();
    }

    public int ShapeCount
    {
        get
        {
            EnsureReady();
            return shapeLibrary != null ? shapeLibrary.Count : 0;
        }
    }

    public virtual void CollectShapesForBag(List<PieceShape> dst)
    {
        if (dst == null)
            return;

        EnsureReady();
        if (shapeLibrary == null)
            return;

        shapeLibrary.CollectShapesForBag(dst);
    }

    public virtual void OnBeforeLock(TetrisBoard board, PieceShape lockingShape, int originX, int originY)
    {
        if (shapeLibrary != null)
            shapeLibrary.NotifyBeforeLock(board, lockingShape, originX, originY);
    }
}
