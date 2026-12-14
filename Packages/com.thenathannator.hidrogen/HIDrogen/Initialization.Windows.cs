#if UNITY_STANDALONE_WIN
using HIDrogen.Backend;
using HIDrogen.Backend.Windows;
using HIDrogen.Backend.USB;

namespace HIDrogen
{
    internal static partial class Initialization
    {
        static partial void PlatformInitialize()
        {
            ServiceManager.TryCreateService<USBService>();
#if UNITY_2022_2_OR_NEWER
            ServiceManager.TryCreateService<XInputBackend>();
#endif
            ServiceManager.TryCreateService<GameInputBackend>();
        }

        static partial void PlatformUninitialize()
        {
        }
    }
}
#endif