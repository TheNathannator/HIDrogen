using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;

namespace HIDrogen.Devices
{
    // Not platform guarded

    using static ControlNames;
    using static DisplayNames;

    // Switch Pro Controllers via hid-generic
    // hid-nintendo is covered by the generic EvdevGamepad layout since it has standard mappings
    [InputControlLayout(hideInUI = true, displayName = "Switch Pro Controller")]
    internal sealed class EvdevSwitchProController_Hid : Gamepad
    {
        internal static void Initialize()
        {
            // these mappings are wack, generic HID moment
            var mappings = new EvdevDeviceMapping()
                .WithKey(input_key_code.BTN_TR_2, (StartButton, DisplayPlus))
                .WithKey(input_key_code.BTN_TL_2, (SelectButton, DisplayMinus))
                // We ignore these in case other software is listening for them
                .WithIgnoredKey(input_key_code.BTN_MODE) // Home
                .WithIgnoredKey(input_key_code.BTN_THUMB_L) // Capture

                .WithKey(input_key_code.BTN_SOUTH, (ButtonSouth, DisplayB))
                .WithKey(input_key_code.BTN_WEST, (ButtonEast, DisplayA))
                .WithKey(input_key_code.BTN_C, (ButtonWest, DisplayY))
                .WithKey(input_key_code.BTN_NORTH, (ButtonNorth, DisplayX))

                .WithHat(0, Dpad)

                .WithKey(input_key_code.BTN_EAST, (LeftShoulder, DisplayL))
                .WithKey(input_key_code.BTN_Z, (RightShoulder, DisplayR))
                .WithKey(input_key_code.BTN_TL, (LeftTrigger, DisplayZL))
                .WithKey(input_key_code.BTN_TR, (RightTrigger, DisplayZR))

                .WithStick(input_abs_code.ABS_X, (LeftStick, DisplayLeftStick))
                .WithStick(input_abs_code.ABS_RX, (RightStick, DisplayRightStick))
                .WithKey(input_key_code.BTN_SELECT, (LeftStickPress, DisplayLeftStickPress))
                .WithKey(input_key_code.BTN_START, (RightStickPress, DisplayRightStickPress));

            // Nintendo Switch Pro Controller
            EvdevLayoutFinder.RegisterLayout<EvdevSwitchProController_Hid>(
                mappings,
                new EvdevDeviceMatcher()
                    .WithDriver(EvdevDefinitions.DriverHidGeneric)
                    .WithHardwareIds(0x057E, 0x2009)
            );

            // HORI licensed controllers
            EvdevLayoutFinder.RegisterLayout<EvdevSwitchProController_Hid>(
                mappings,
                new EvdevDeviceMatcher()
                    .WithDriver(EvdevDefinitions.DriverHidGeneric)
                    .WithHardwareIds(0x0F0D, 0x00F6)
            );

            // PDP Afterglow
            EvdevLayoutFinder.RegisterLayout<EvdevSwitchProController_Hid>(
                mappings,
                new EvdevDeviceMatcher()
                    .WithDriver(EvdevDefinitions.DriverHidGeneric)
                    .WithHardwareIds(0x0E6F, 0x018C)
            );

            // Some third-party Pro Controllers have their hardware IDs set to 0 and are only identifiable by name
            // Specific examples include:
            // - "Lic Pro Controller"
            // - "Nintendo Wireless Gamepad"
            // To be as broad as possible, we match against anything ending in "Pro Controller" or "Wireless Gamepad"
            EvdevLayoutFinder.RegisterLayout<EvdevSwitchProController_Hid>(
                mappings,
                new EvdevDeviceMatcher()
                    .WithDriver(EvdevDefinitions.DriverHidGeneric)
                    .WithHardwareIds(0x0000, 0x0000)
                    .WithProduct(".*Pro Controller")
            );
            EvdevLayoutFinder.RegisterLayout<EvdevSwitchProController_Hid>(
                mappings,
                new EvdevDeviceMatcher()
                    .WithDriver(EvdevDefinitions.DriverHidGeneric)
                    .WithHardwareIds(0x0000, 0x0000)
                    .WithProduct(".*Wireless Gamepad")
            );
        }
    }
}
