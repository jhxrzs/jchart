using System;
using JH;
using UnityEngine;

/// <summary>将一个画廊页面固定绑定到它从编辑源生成的配置。</summary>
[Serializable]
public struct GalleryPageDefinition
{
    /// <summary>画廊导航使用的页面身份。</summary>
    [SerializeField] private string id;

    /// <summary>页面由 Unity 编辑对象编译得到的运行时配置。</summary>
    [SerializeField] private ChartDefinition definition;

    /// <summary>画廊导航使用的页面身份。</summary>
    public string Id => id;

    /// <summary>页面由 Unity 编辑对象编译得到的运行时配置。</summary>
    public ChartDefinition Definition => definition;
}
