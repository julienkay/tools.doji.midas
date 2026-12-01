using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Doji.AI.Depth.Samples {

    /// <summary>
    /// Lets the samples run with either input handling in Player Settings: the Input Manager, the Input System
    /// package, or both.
    /// </summary>
    public static class SampleInput {

        /// <summary>
        /// Replaces the scene's <see cref="StandaloneInputModule"/> with an <c>InputSystemUIInputModule</c> when the
        /// project uses only the Input System package. Call it in <c>Awake</c>.
        /// </summary>
        public static void UseMatchingUIInputModule() {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var eventSystem = EventSystem.current != null ? EventSystem.current : Object.FindAnyObjectByType<EventSystem>();
            if (eventSystem == null) {
                return;
            }
            var standalone = eventSystem.GetComponent<StandaloneInputModule>();
            if (standalone != null) {
                Object.DestroyImmediate(standalone);
            }
            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null) {
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            }
#endif
        }
    }
}
