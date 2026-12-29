using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Tests
{
    public class SegmentedHorizontalLayoutGroupTests
    {
        private const float ChildWidth = 50f;
        private readonly List<GameObject> m_Created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < m_Created.Count; i++)
            {
                if (m_Created[i] != null)
                    Object.DestroyImmediate(m_Created[i]);
            }
            m_Created.Clear();
        }

        [Test]
        public void EmptySegments_MatchHorizontalLayoutGroup()
        {
            var referenceGo = CreateTracked("ReferenceHorizontal", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            var reference = referenceGo.GetComponent<HorizontalLayoutGroup>();
            reference.childControlWidth = true;
            reference.childControlHeight = true;
            reference.childForceExpandWidth = false;
            reference.childForceExpandHeight = false;
            reference.childAlignment = TextAnchor.UpperLeft;
            referenceGo.GetComponent<RectTransform>().sizeDelta = new Vector2(600f, 100f);
            List<RectTransform> referenceChildren = CreateChildren(referenceGo.transform, 5);

            var group = CreateGroup(out List<RectTransform> children);

            const float spacing = 12f;
            reference.spacing = spacing;
            reference.padding = new RectOffset(10, 14, 6, 8);
            group.spacing = spacing;
            group.padding = new RectOffset(10, 14, 6, 8);

            ForceRebuild(referenceGo.GetComponent<RectTransform>());
            ForceRebuild(group.GetComponent<RectTransform>());

            Assert.AreEqual(referenceGo.GetComponent<RectTransform>().rect.width, group.GetComponent<RectTransform>().rect.width, 0.01f);
            for (int i = 0; i < children.Count; i++)
                Assert.That(children[i].localPosition.x, Is.EqualTo(referenceChildren[i].localPosition.x).Within(0.01f), $"child {i}");
        }

        [Test]
        public void Segments_UseInnerAndAfterSpacing_AndBaseSpacingForRemainder()
        {
            var group = CreateGroup(out List<RectTransform> children);
            group.spacing = 6f;
            group.padding = new RectOffset(0, 0, 0, 0);
            group.segments = new List<SegmentedHorizontalLayoutGroup.Segment>
            {
                new SegmentedHorizontalLayoutGroup.Segment { count = 2, spacing = 4f, spacingAfter = 25f },
                new SegmentedHorizontalLayoutGroup.Segment { count = 2, spacing = 8f, spacingAfter = 40f }
            };

            ForceRebuild(group.GetComponent<RectTransform>());

            float[] expectedGapAfter = { 4f, 25f, 8f, 40f };
            for (int i = 0; i < children.Count - 1; i++)
            {
                float actualGap = children[i + 1].localPosition.x - children[i].localPosition.x - ChildWidth;
                Assert.That(actualGap, Is.EqualTo(expectedGapAfter[i]).Within(0.01f), $"gap after slot {i}");
            }

            float expectedPreferredWidth = 5 * ChildWidth + 4f + 25f + 8f + 40f;
            Assert.That(LayoutUtility.GetPreferredWidth(group.GetComponent<RectTransform>()), Is.EqualTo(expectedPreferredWidth).Within(0.01f));
        }

        [Test]
        public void UnsegmentedTail_UsesBaseSpacing_AndSkipsEmptyOrNullSegments()
        {
            var group = CreateGroup(out List<RectTransform> children, 4);
            group.spacing = 6f;
            group.padding = new RectOffset(0, 0, 0, 0);
            group.segments = new List<SegmentedHorizontalLayoutGroup.Segment>
            {
                new SegmentedHorizontalLayoutGroup.Segment { count = 0, spacing = 999f, spacingAfter = 999f },
                null,
                new SegmentedHorizontalLayoutGroup.Segment { count = 1, spacing = 100f, spacingAfter = 20f }
            };

            ForceRebuild(group.GetComponent<RectTransform>());

            float[] expectedGapAfter = { 20f, 6f, 6f };
            for (int i = 0; i < children.Count - 1; i++)
            {
                float actualGap = children[i + 1].localPosition.x - children[i].localPosition.x - ChildWidth;
                Assert.That(actualGap, Is.EqualTo(expectedGapAfter[i]).Within(0.01f), $"gap after slot {i}");
            }
        }

        [Test]
        public void ReverseArrangement_SegmentsFollowVisualLeftToRightOrder()
        {
            var group = CreateGroup(out List<RectTransform> children, 4);
            group.padding = new RectOffset(0, 0, 0, 0);
            group.reverseArrangement = true;
            group.segments = new List<SegmentedHorizontalLayoutGroup.Segment>
            {
                new SegmentedHorizontalLayoutGroup.Segment { count = 2, spacing = 5f, spacingAfter = 30f }
            };

            ForceRebuild(group.GetComponent<RectTransform>());

            Assert.That(children[3].localPosition.x, Is.LessThan(children[2].localPosition.x));
            Assert.That(children[3].localPosition.x, Is.LessThan(children[1].localPosition.x));

            float visualGap01 = children[2].localPosition.x - children[3].localPosition.x - ChildWidth;
            float visualGap12 = children[1].localPosition.x - children[2].localPosition.x - ChildWidth;
            Assert.That(visualGap01, Is.EqualTo(5f).Within(0.01f));
            Assert.That(visualGap12, Is.EqualTo(30f).Within(0.01f));
        }

        private SegmentedHorizontalLayoutGroup CreateGroup(out List<RectTransform> children, int childCount = 5)
        {
            var go = CreateTracked("SegmentedGroup", typeof(RectTransform), typeof(SegmentedHorizontalLayoutGroup));
            var group = go.GetComponent<SegmentedHorizontalLayoutGroup>();
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            group.childAlignment = TextAnchor.UpperLeft;

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(600f, 100f);
            children = CreateChildren(go.transform, childCount);
            return group;
        }

        private static List<RectTransform> CreateChildren(Transform parent, int count)
        {
            var result = new List<RectTransform>();
            for (int i = 0; i < count; i++)
            {
                var child = new GameObject($"Child_{i}", typeof(RectTransform), typeof(LayoutElement));
                child.transform.SetParent(parent, false);
                var le = child.GetComponent<LayoutElement>();
                le.minWidth = ChildWidth;
                le.preferredWidth = ChildWidth;
                le.flexibleWidth = 0f;
                result.Add(child.GetComponent<RectTransform>());
            }
            return result;
        }

        private GameObject CreateTracked(string name, params System.Type[] components)
        {
            var go = new GameObject(name, components);
            m_Created.Add(go);
            return go;
        }

        private static void ForceRebuild(RectTransform rect)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
    }
}
