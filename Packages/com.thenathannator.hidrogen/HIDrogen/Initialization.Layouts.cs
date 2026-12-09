using HIDrogen.Controls;
using HIDrogen.Devices;
using HIDrogen.Devices.LowLevel;

namespace HIDrogen
{
    internal static partial class Initialization
    {
        private static void RegisterLayouts()
        {
            // Layout finders
            EvdevLayoutFinder.Initialize();

            // Controls
            IntegerAxisControl.Initialize();
            IntegerButtonControl.Initialize();

            #region XInput

            XInputControllerUniversal.Initialize();

            #endregion

            #region HID

            SwitchProControllerPatches.Initialize();

            #endregion

            #region Evdev

            // Fallback device layouts
            EvdevJoystick.Initialize();

            // Gamepads
            EvdevGamepad.Initialize();
            EvdevSteamControllerV1.Initialize();
            EvdevSteamControllerV2.Initialize();
            EvdevSteamDeck.Initialize();
            EvdevSteamVirtualController.Initialize();
            EvdevSwitchProController_Hid.Initialize();
            XpadGamepad.Initialize();

            // Wiimote
            EvdevWiimote.Initialize();

            #endregion
        }
    }
}
