using UnityEngine.InputSystem.Utilities;

namespace HIDrogen.Devices.LowLevel
{
    internal static class GameInputDefinitions
    {
        public const string InterfaceName = "GameInput";
        public static readonly FourCC InputFormat = new FourCC('G', 'I', 'P');
        public static readonly FourCC OutputFormat = new FourCC('G', 'I', 'P', 'O');
    }
}
