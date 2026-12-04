using UnityEngine;

namespace xpTURN.Feedback.Tests
{
    // a component of the user's holding a Progress Bar's settings — saved with the scene or the prefab it is on
    [AddComponentMenu("")]
    public sealed class ProgressBarSettingsHolder : MonoBehaviour
    {
        public ProgressBarSettings m_Settings = ProgressBarSettings.Default;
    }
}
