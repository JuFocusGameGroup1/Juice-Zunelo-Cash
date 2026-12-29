using UnityEditor;
using UnityEditor.UI;
using UnityEngine;

namespace JuiceZuneloCash.EditorTools
{
    [CustomEditor(typeof(SegmentedHorizontalLayoutGroup))]
    [CanEditMultipleObjects]
    public class SegmentedHorizontalLayoutGroupEditor : HorizontalOrVerticalLayoutGroupEditor
    {
        private SerializedProperty m_Segments;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_Segments = serializedObject.FindProperty("m_Segments");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(m_Segments, true);
            EditorGUILayout.HelpBox("Spacing 作为未分段节点之间的默认间距；各分段使用自身的 Spacing（段内）和 Spacing After（段后）。", MessageType.None);
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            base.OnInspectorGUI();
        }
    }
}
