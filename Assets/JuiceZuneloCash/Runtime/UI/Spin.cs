using UnityEngine;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>Slowly spins a UI element (the light burst behind rewards). Uses unscaled time.</summary>
    public sealed class Spin : MonoBehaviour
    {
        public float DegreesPerSecond = -28f;

        private void Update()
        {
            transform.Rotate(0f, 0f, DegreesPerSecond * Time.unscaledDeltaTime);
        }
    }
}
