using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
[AddComponentMenu("Layout/Segmented Horizontal Layout Group", 151)]
public class SegmentedHorizontalLayoutGroup : HorizontalOrVerticalLayoutGroup
{
    [Serializable]
    public class Segment
    {
        [Tooltip("当前分段包含的子节点数量（按从左到右的排列顺序计算，自动忽略隐藏或被 LayoutElement.ignore 忽略的节点）")]
        [Min(0)]
        public int count = 1;

        [Tooltip("分段内部相邻子节点之间的间距")]
        public float spacing = 0f;

        [Tooltip("当前分段最后一个节点与下一个节点（下一段的开头或未分段剩余节点）之间的间距")]
        public float spacingAfter = 0f;
    }

    [SerializeField]
    [Tooltip("分段列表。按从左到右的顺序消耗子节点；超出所有分段数量之和的剩余子节点使用基础 Spacing 排列")]
    private List<Segment> m_Segments = new List<Segment>();

    public List<Segment> segments
    {
        get { return m_Segments; }
        set { SetProperty(ref m_Segments, value); }
    }

    [NonSerialized]
    private List<float> m_GapsAfter = new List<float>();

    protected SegmentedHorizontalLayoutGroup()
    {
    }

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();
        EnsureGapCache();
        CalcAlongAxis(0);
    }

    public override void CalculateLayoutInputVertical()
    {
        EnsureGapCache();
        CalcAlongAxis(1);
    }

    public override void SetLayoutHorizontal()
    {
        EnsureGapCache();
        SetChildrenAlongAxis(0);
    }

    public override void SetLayoutVertical()
    {
        EnsureGapCache();
        SetChildrenAlongAxis(1);
    }

    [ContextMenu("Rebuild Layout")]
    public void RebuildLayout()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    private void EnsureGapCache()
    {
        int childCount = rectChildren.Count;
        m_GapsAfter.Clear();
        for (int i = 0; i < childCount; i++)
            m_GapsAfter.Add(spacing);

        int slot = 0;
        for (int s = 0; s < m_Segments.Count && slot < childCount; s++)
        {
            Segment seg = m_Segments[s];
            if (seg == null || seg.count <= 0)
                continue;

            int end = Mathf.Min(childCount, slot + seg.count);
            for (int k = slot; k < end; k++)
                m_GapsAfter[k] = k == end - 1 ? seg.spacingAfter : seg.spacing;

            slot = end;
        }
    }

    private void CalcAlongAxis(int axis)
    {
        float combinedPadding = axis == 0 ? padding.horizontal : padding.vertical;
        bool controlSize = axis == 0 ? m_ChildControlWidth : m_ChildControlHeight;
        bool useScale = axis == 0 ? m_ChildScaleWidth : m_ChildScaleHeight;
        bool childForceExpandSize = axis == 0 ? m_ChildForceExpandWidth : m_ChildForceExpandHeight;

        float totalMin = combinedPadding;
        float totalPreferred = combinedPadding;
        float totalFlexible = 0f;

        bool alongOtherAxis = axis == 1;
        int childCount = rectChildren.Count;
        for (int k = 0; k < childCount; k++)
        {
            RectTransform child = rectChildren[GetChildIndexForVisualSlot(k, childCount)];
            float min, preferred, flexible;
            GetChildSizes(child, axis, controlSize, childForceExpandSize, out min, out preferred, out flexible);

            if (useScale)
            {
                float scaleFactor = child.localScale[axis];
                min *= scaleFactor;
                preferred *= scaleFactor;
                flexible *= scaleFactor;
            }

            if (alongOtherAxis)
            {
                totalMin = Mathf.Max(min + combinedPadding, totalMin);
                totalPreferred = Mathf.Max(preferred + combinedPadding, totalPreferred);
                totalFlexible = Mathf.Max(flexible, totalFlexible);
            }
            else
            {
                totalMin += min;
                totalPreferred += preferred;
                totalFlexible += flexible;
                if (k < childCount - 1)
                {
                    totalMin += m_GapsAfter[k];
                    totalPreferred += m_GapsAfter[k];
                }
            }
        }

        totalPreferred = Mathf.Max(totalMin, totalPreferred);
        SetLayoutInputForAxis(totalMin, totalPreferred, totalFlexible, axis);
    }

    private void SetChildrenAlongAxis(int axis)
    {
        float size = rectTransform.rect.size[axis];
        bool controlSize = axis == 0 ? m_ChildControlWidth : m_ChildControlHeight;
        bool useScale = axis == 0 ? m_ChildScaleWidth : m_ChildScaleHeight;
        bool childForceExpandSize = axis == 0 ? m_ChildForceExpandWidth : m_ChildForceExpandHeight;
        float alignmentOnAxis = GetAlignmentOnAxis(axis);

        int childCount = rectChildren.Count;
        if (axis == 1)
        {
            float innerSize = size - padding.vertical;
            for (int k = 0; k < childCount; k++)
            {
                RectTransform child = rectChildren[GetChildIndexForVisualSlot(k, childCount)];
                float min, preferred, flexible;
                GetChildSizes(child, axis, controlSize, childForceExpandSize, out min, out preferred, out flexible);
                float scaleFactor = useScale ? child.localScale[axis] : 1f;

                float requiredSpace = Mathf.Clamp(innerSize, min, flexible > 0 ? size : preferred);
                float startOffset = GetStartOffset(axis, requiredSpace * scaleFactor);
                if (controlSize)
                {
                    SetChildAlongAxisWithScale(child, axis, startOffset, requiredSpace, scaleFactor);
                }
                else
                {
                    float offsetInCell = (requiredSpace - child.sizeDelta[axis]) * alignmentOnAxis;
                    SetChildAlongAxisWithScale(child, axis, startOffset + offsetInCell, scaleFactor);
                }
            }
        }
        else
        {
            float pos = padding.left;
            float itemFlexibleMultiplier = 0f;
            float surplusSpace = size - GetTotalPreferredSize(axis);

            if (surplusSpace > 0)
            {
                if (GetTotalFlexibleSize(axis) == 0)
                    pos = GetStartOffset(axis, GetTotalPreferredSize(axis) - padding.horizontal);
                else if (GetTotalFlexibleSize(axis) > 0)
                    itemFlexibleMultiplier = surplusSpace / GetTotalFlexibleSize(axis);
            }

            float minMaxLerp = 0f;
            if (GetTotalMinSize(axis) != GetTotalPreferredSize(axis))
                minMaxLerp = Mathf.Clamp01((size - GetTotalMinSize(axis)) / (GetTotalPreferredSize(axis) - GetTotalMinSize(axis)));

            for (int k = 0; k < childCount; k++)
            {
                RectTransform child = rectChildren[GetChildIndexForVisualSlot(k, childCount)];
                float min, preferred, flexible;
                GetChildSizes(child, axis, controlSize, childForceExpandSize, out min, out preferred, out flexible);
                float scaleFactor = useScale ? child.localScale[axis] : 1f;

                float childSize = Mathf.Lerp(min, preferred, minMaxLerp);
                childSize += flexible * itemFlexibleMultiplier;
                if (controlSize)
                {
                    SetChildAlongAxisWithScale(child, axis, pos, childSize, scaleFactor);
                }
                else
                {
                    float offsetInCell = (childSize - child.sizeDelta[axis]) * alignmentOnAxis;
                    SetChildAlongAxisWithScale(child, axis, pos + offsetInCell, scaleFactor);
                }
                pos += childSize * scaleFactor + m_GapsAfter[k];
            }
        }
    }

    private int GetChildIndexForVisualSlot(int visualIndex, int childCount)
    {
        return m_ReverseArrangement ? childCount - 1 - visualIndex : visualIndex;
    }

    private void GetChildSizes(RectTransform child, int axis, bool controlSize, bool childForceExpand,
        out float min, out float preferred, out float flexible)
    {
        if (!controlSize)
        {
            min = child.sizeDelta[axis];
            preferred = min;
            flexible = 0f;
        }
        else
        {
            min = LayoutUtility.GetMinSize(child, axis);
            preferred = LayoutUtility.GetPreferredSize(child, axis);
            flexible = LayoutUtility.GetFlexibleSize(child, axis);
        }

        if (childForceExpand)
            flexible = Mathf.Max(flexible, 1f);
    }
}
