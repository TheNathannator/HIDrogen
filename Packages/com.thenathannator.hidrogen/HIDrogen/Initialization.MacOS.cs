#if UNITY_STANDALONE_OSX
using HIDrogen.Backend;
using HIDrogen.Services.USB;

namespace HIDrogen
{
    internal static partial class Initialization
    {
        static partial void PlatformInitialize()
        {
            BackendManager.TryCreateService<USBService>();
        }

        static partial void PlatformUninitialize()
        {
        }
    }
}
#endif