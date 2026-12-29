using UnityEngine;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// Base of the prefab-backed views. A view never builds nodes: its prefab carries the
    /// hierarchy and the view holds references to the nodes it reads or changes. References are
    /// resolved by node name, so <see cref="CollectReferences"/> runs twice — in the editor when
    /// UiPrefabBuilder writes the prefab (the result is saved with it) and, when a prefab was
    /// edited by hand until a reference went missing, again when the view wakes up.
    /// </summary>
    public abstract class UiView : MonoBehaviour
    {
        private bool _collected;

        protected virtual void Awake()
        {
            EnsureCollected();
        }

        /// <summary>
        /// Views nested in GameBoot.prefab are bound from GameBoot.Awake, which runs before their
        /// own Awake (and never for an inactive screen), so Bind resolves the references itself.
        /// </summary>
        protected void EnsureCollected()
        {
            if (!_collected)
            {
                CollectReferences();
            }
        }

        /// <summary>
        /// Child component by node path (<c>"Frame/Title"</c>). A missing node is a hand-edited
        /// prefab that renamed it, so it is reported — a view that runs without it silently does nothing.
        /// </summary>
        protected T Find<T>(string path) where T : Component
        {
            T component = FindOptional<T>(path);
            if (component == null)
            {
                Debug.LogWarning("[Juice Zunelo Cash] " + name + ": node '" + path + "' is missing or has no " + typeof(T).Name + ".");
            }

            return component;
        }

        /// <summary>As <see cref="Find{T}"/>, for a node that may legitimately be absent.</summary>
        protected T FindOptional<T>(string path) where T : Component
        {
            Transform node = string.IsNullOrEmpty(path) ? transform : transform.Find(path);
            return node != null ? node.GetComponent<T>() : null;
        }

        /// <summary>Child components under a node, in hierarchy order.</summary>
        protected T[] FindAll<T>(string parentPath) where T : Component
        {
            Transform parent = string.IsNullOrEmpty(parentPath) ? transform : transform.Find(parentPath);
            return parent != null ? parent.GetComponentsInChildren<T>(true) : new T[0];
        }

        /// <summary>Fills the serialized references from the prefab's nodes.</summary>
        public void CollectReferences()
        {
            Collect();
            _collected = true;
        }

        protected abstract void Collect();
    }
}
