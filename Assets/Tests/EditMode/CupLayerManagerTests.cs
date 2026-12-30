using System.Collections.Generic;
using JuiceZuneloCash.Runtime.Board;
using NUnit.Framework;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
    public class CupLayerManagerTests
    {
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
        public void LowerPositionYGetsHigherSortingOrder()
        {
            Assert.Greater(CupLayerManager.ComputeSortingOrder(1f), CupLayerManager.ComputeSortingOrder(5f), "lower Y (1) covers higher Y (5)");
            Assert.Greater(CupLayerManager.ComputeSortingOrder(5f), CupLayerManager.ComputeSortingOrder(9f), "lower Y (5) covers higher Y (9)");
            Assert.AreEqual(1, CupLayerManager.ComputeSortingOrder(5f) - CupLayerManager.ComputeSortingOrder(5.01f), "0.01 world unit Y difference gives 1 order step");
        }

        [Test]
        public void SortingBandStaysBetweenLinesAndShooter()
        {
            Assert.AreEqual(CupLayerManager.MinCupSortingOrder, CupLayerManager.ComputeSortingOrder(10000f), "very high Y clamps to Min");
            Assert.AreEqual(CupLayerManager.MaxCupSortingOrder, CupLayerManager.ComputeSortingOrder(-10000f), "very low Y clamps to Max");
            Assert.Greater(CupLayerManager.MinCupSortingOrder, 0, "cups stay above floor/fail lines at order 0");
            Assert.Less(CupLayerManager.MaxCupSortingOrder, CupLayerManager.ShooterSortingOrder, "shooter cup renders above all cups");
            Assert.Greater(CupLayerManager.AimLineSortingOrder, 0, "aim line stays above floor/fail lines");
            Assert.Less(CupLayerManager.AimLineSortingOrder, CupLayerManager.MinShadowSortingOrder, "aim line renders below cup shadows");
            Assert.Less(CupLayerManager.MaxShadowSortingOrder, CupLayerManager.MinCupSortingOrder, "cup shadows stay below all cups");
            Assert.Less(CupLayerManager.ShooterSortingOrder, CupLayerManager.ExplosionSortingOrder);
        }

        [Test]
        public void ManagerAppliesAndReordersCupsByPositionY()
        {
            var host = CreateTracked("CupLayerHost", typeof(CupLayerManager));
            var manager = host.GetComponent<CupLayerManager>();

            MergeElement highCup = CreateCup("HighCup", new Vector3(0f, 7f, 0f));
            MergeElement lowCup = CreateCup("LowCup", new Vector3(0f, 2f, 0f));
            manager.Register(highCup);
            manager.Register(lowCup);
            manager.ApplyNow();

            Assert.AreEqual(2, manager.Count);
            Assert.Less(highCup.Renderer.sortingOrder, lowCup.Renderer.sortingOrder, "initially low Y cup covers high Y cup");
            Assert.GreaterOrEqual(highCup.Renderer.sortingOrder, CupLayerManager.MinCupSortingOrder);
            Assert.LessOrEqual(lowCup.Renderer.sortingOrder, CupLayerManager.MaxCupSortingOrder);

            // Move highCup below lowCup: it should now cover lowCup after ApplyNow.
            highCup.transform.position = new Vector3(0f, 1f, 0f);
            manager.ApplyNow();
            Assert.Greater(highCup.Renderer.sortingOrder, lowCup.Renderer.sortingOrder, "after moving below, cup covers the other cup");

            manager.Unregister(highCup);
            Assert.AreEqual(1, manager.Count);
            manager.Clear();
            Assert.AreEqual(0, manager.Count);
        }

        private MergeElement CreateCup(string name, Vector3 position)
        {
            var go = CreateTracked(name, typeof(Rigidbody2D), typeof(MergeElement));
            go.transform.position = position;
            var visual = CreateTracked(name + "_Visual", typeof(SpriteRenderer));
            visual.transform.SetParent(go.transform, false);
            return go.GetComponent<MergeElement>();
        }

        private GameObject CreateTracked(string name, params System.Type[] components)
        {
            var go = new GameObject(name, components);
            m_Created.Add(go);
            return go;
        }
    }
}
