// Ignore initialization if in editor and current build platform doesn't match editor runtime platform
#if !UNITY_EDITOR || (UNITY_STANDALONE_WIN && UNITY_EDITOR_WIN) || (UNITY_STANDALONE_OSX && UNITY_EDITOR_OSX) || (UNITY_STANDALONE_LINUX && UNITY_EDITOR_LINUX)
#define SAFE_TO_INITIALIZE
#endif

using HIDrogen.Backend;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen
{
    /// <summary>
    /// Handles initialization of the package.
    /// </summary>
    internal static partial class Initialization
    {
        /// <summary>
        /// Initializes everything.
        /// </summary>
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#else
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSplashScreen)]
#endif
        internal static void Initialize()
        {
            RegisterLayouts();

#if SAFE_TO_INITIALIZE
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Uninitialize;
            UnityEditor.EditorApplication.quitting += Uninitialize;
#else
            UnityEngine.Application.quitting += Uninitialize;
#endif

            try
            {
                Logging.Verbose("Initializing backends");
                PlatformInitialize();

                // Delay starting of backends until layouts have been registered
                // Without this, devices get re-created when better-matching layouts get registered,
                // which brings about trouble without special handling (e.g. "ghost" devices lingering
                // in the editor, or evdev layouts not working at all)
                InputSystem.onAfterUpdate += DelayedStart;
            }
            catch (System.Exception ex)
            {
                Logging.Exception("Failed to initialize backends", ex);
            }
#endif
        }

        internal static void DelayedStart()
        {
#if SAFE_TO_INITIALIZE
            InputSystem.onAfterUpdate -= DelayedStart;

            try
            {
                Logging.Verbose("Starting backends");

                BackendManager.Start();
                BackendDeviceManager.Start();

                InputSystem.onBeforeUpdate += OnUpdate;
                InputSystem.onDeviceChange += OnDeviceChange;
                unsafe { InputSystem.onDeviceCommand += OnDeviceCommand; }
            }
            catch (System.Exception ex)
            {
                Logging.Exception("Failed to start backends", ex);
            }
#endif
        }

        internal static void Uninitialize()
        {
#if SAFE_TO_INITIALIZE
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Uninitialize;
            UnityEditor.EditorApplication.quitting -= Uninitialize;
#else
            UnityEngine.Application.quitting -= Uninitialize;
#endif

            try
            {
                Logging.Verbose("Uninitializing backends");

                InputSystem.onBeforeUpdate -= OnUpdate;
                InputSystem.onDeviceChange -= OnDeviceChange;
                unsafe { InputSystem.onDeviceCommand -= OnDeviceCommand; }

                BackendDeviceManager.Stop();
                BackendManager.Stop();

                PlatformUninitialize();
            }
            catch (System.Exception ex)
            {
                Logging.Exception("Failed to uninitialize backends", ex);
            }
#endif
        }

        static partial void PlatformInitialize();
        static partial void PlatformUninitialize();

        private static void OnUpdate()
        {
            BackendManager.Update();
            BackendDeviceManager.Update();
        }

        private static void OnDeviceChange(InputDevice inputDevice, InputDeviceChange change)
        {
            BackendDeviceManager.OnDeviceChange(inputDevice, change);
        }

        private static unsafe long? OnDeviceCommand(InputDevice inputDevice, InputDeviceCommand* command)
        {
            return BackendDeviceManager.OnDeviceCommand(inputDevice, command);
        }
    }
}
