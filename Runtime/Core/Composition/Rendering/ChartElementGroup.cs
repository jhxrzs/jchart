using UnityEngine;

namespace JH
{
    /// <summary>在同一个绘制层内收纳并排序实际进行绘制的图元对象。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    internal sealed class ChartElementGroup : MonoBehaviour
    {
    }
}
