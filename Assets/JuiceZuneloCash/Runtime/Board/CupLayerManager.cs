using System.Collections.Generic;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    /// <summary>
    /// Manages render order of Cups by world Position Y: higher Y renders earlier (further back),
    /// lower Y renders later and covers higher-Y Cups. Fixed board layers around cups: background (-11/-10)
    /// and floor/fail lines (0), then AimLine (10) below cup shadows (50~95) and all cups (100~1900);
    /// cup shadows stay below all cups; ShooterCup (2000) / Explosion (2005) render above all cups. Updates in
    /// LateUpdate after physics movement so moving/falling cups re-sort every frame.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class CupLayerManager : MonoBehaviour
    {
        public const int MinCupSortingOrder = 100;
        public const int MaxCupSortingOrder = 1900;

        /// <summary>Shadows render below every cup (and above floor/fail lines at 0) so all shadows batch together.</summary>
        public const int MinShadowSortingOrder = 50;
        public const int MaxShadowSortingOrder = 95;

        /// <summary>100 order steps per world unit: 0.01 world unit (1 design pixel at 100 PPU) = 1 order step.</summary>
        public const float SortingOrdersPerUnit = 100f;

        // Aim guide sits above floor/fail lines (0) but below cup shadows (50~95) and all cups (100~1900), like Juice AimGuide=100.
        public const int AimLineSortingOrder = 10;
        // Fixed board overlays kept above every Cup so cups never cover the shooter or explosion.
        public const int ShooterSortingOrder = 2000;
        public const int ExplosionSortingOrder = 2005;

        private readonly List<MergeElement> _elements = new List<MergeElement>();

        public int Count
        {
            get
            {
                PruneDestroyed();
                return _elements.Count;
            }
        }

        /// <summary>Higher Position Y gives a smaller sortingOrder (drawn earlier, occluded by lower-Y Cups).</summary>
        public static int ComputeSortingOrder(float worldY)
        {
            int order = MaxCupSortingOrder - Mathf.RoundToInt(worldY * SortingOrdersPerUnit);
            return Mathf.Clamp(order, MinCupSortingOrder, MaxCupSortingOrder);
        }

        /// <summary>Shadow sorting order inside [MinShadowSortingOrder, MaxShadowSortingOrder], never overlapping cup orders.</summary>
        public static int ComputeShadowSortingOrder(float worldY)
        {
            int order = Mathf.RoundToInt(95f - worldY * 10f);
            return Mathf.Clamp(order, MinShadowSortingOrder, MaxShadowSortingOrder);
        }

        public void Register(MergeElement element)
        {
            if (element == null || _elements.Contains(element))
            {
                return;
            }

            _elements.Add(element);
            ApplyTo(element);
        }

        public void Unregister(MergeElement element)
        {
            _elements.Remove(element);
        }

        public void Clear()
        {
            _elements.Clear();
        }

        /// <summary>Applies Y-based sorting to all registered live Cups immediately.</summary>
        public void ApplyNow()
        {
            for (int i = _elements.Count - 1; i >= 0; i--)
            {
                MergeElement element = _elements[i];
                if (element == null || !element.gameObject.activeInHierarchy)
                {
                    if (element == null) _elements.RemoveAt(i);
                    continue;
                }

                ApplyTo(element);
            }
        }

        private void LateUpdate()
        {
            ApplyNow();
        }

        private void PruneDestroyed()
        {
            for (int i = _elements.Count - 1; i >= 0; i--)
            {
                if (_elements[i] == null) _elements.RemoveAt(i);
            }
        }

        private static void ApplyTo(MergeElement element)
        {
            int order = ComputeSortingOrder(element.transform.position.y);
            SpriteRenderer renderer = element.Renderer;
            if (renderer != null && renderer.sortingOrder != order)
            {
                renderer.sortingOrder = order;
            }

            SpriteRenderer shadow = element.ShadowRenderer;
            if (shadow != null)
            {
                int shadowOrder = ComputeShadowSortingOrder(element.transform.position.y);
                if (shadow.sortingOrder != shadowOrder) shadow.sortingOrder = shadowOrder;
            }
        }
    }
}
