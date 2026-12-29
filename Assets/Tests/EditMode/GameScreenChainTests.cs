using System.Reflection;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Tests
{
    public class GameScreenChainTests
    {
        private GameObject m_Instance;
        private GameScreen m_Screen;
        private GameSession m_Session;

        [SetUp]
        public void SetUp()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/JuiceZuneloCash/ABResources/UI/GameScreen.prefab");
            Assert.IsNotNull(prefab);
            m_Instance = Object.Instantiate(prefab);
            m_Screen = m_Instance.GetComponent<GameScreen>();
            Assert.IsNotNull(m_Screen);

            var artGuids = UnityEditor.AssetDatabase.FindAssets("t:GameArt");
            Assert.IsNotEmpty(artGuids);
            GameArt art = UnityEditor.AssetDatabase.LoadAssetAtPath<GameArt>(
                UnityEditor.AssetDatabase.GUIDToAssetPath(artGuids[0]));
            typeof(GameScreen).GetField("_art", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(m_Screen, art);
            typeof(GameScreen).GetMethod("Collect", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m_Screen, null);

            m_Session = TestSessions.Create();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Instance != null)
            {
                Object.DestroyImmediate(m_Instance);
            }
        }

        [Test]
        public void ZeroRewardTiersHideTextBgAndTextInChainTray()
        {
            m_Screen.RefreshChain(m_Session);

            Transform content = m_Screen.transform.Find("ChainTray/Chain/Scroll View/Viewport/Content");
            Assert.IsNotNull(content);
            Assert.GreaterOrEqual(content.childCount, 16);

            int zeroChecked = 0, positiveChecked = 0;
            for (int i = 0; i < 16; i++)
            {
                int tier = i + 1;
                Transform item = content.GetChild(i);
                Transform textBg = item.Find("TextBg");
                Assert.IsNotNull(textBg, "item " + item.name + " has TextBg");
                Transform textNode = textBg.Find("Text");
                if (textNode == null) textNode = item.Find("Text");
                Assert.IsNotNull(textNode, "item has Text node");

                double reward = m_Session.Config.Merge.GetTierReward(tier);
                if (reward <= 0d)
                {
                    zeroChecked++;
                    Assert.IsFalse(textBg.gameObject.activeSelf, "TextBg hidden when reward is 0 at tier " + tier);
                    Assert.IsFalse(textNode.gameObject.activeSelf, "Text hidden when reward is 0 at tier " + tier);
                }
                else
                {
                    positiveChecked++;
                    Assert.IsTrue(textBg.gameObject.activeSelf, "TextBg visible when reward > 0 at tier " + tier);
                    Assert.IsTrue(textNode.gameObject.activeSelf, "Text visible when reward > 0 at tier " + tier);
                    Assert.IsFalse(string.IsNullOrEmpty(textNode.GetComponent<Text>().text));
                }
            }

            Assert.Greater(zeroChecked, 0, "config has zero-reward tiers (1-8)");
            Assert.Greater(positiveChecked, 0, "config has positive-reward tiers (9-16)");
        }
    }
}
