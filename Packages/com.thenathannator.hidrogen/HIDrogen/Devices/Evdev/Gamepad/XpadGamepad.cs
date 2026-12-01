using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;

namespace HIDrogen.Devices
{
    // Not platform guarded

    using static ControlNames;
    using static DisplayNames;

    [InputControlLayout(hideInUI = true, displayName = "XInput Controller")]
    internal sealed class XpadGamepad : Gamepad
    {
        internal static void Initialize()
        {
            var mappings = new EvdevDeviceMapping()
                .WithKey(input_key_code.BTN_START, (StartButton, DisplayMenu))
                .WithKey(input_key_code.BTN_SELECT, (SelectButton, DisplayView))
                // We ignore these in case other software is listening for them
                .WithIgnoredKey(input_key_code.BTN_MODE) // System
                .WithIgnoredKey(input_key_code.KEY_RECORD) // Share

                // xpad uses BTN_A/B/X/Y for mapping face buttons instead of BTN_SOUTH/EAST/WEST/NORTH.
                // Because BTN_X and BTN_Y refer to BTN_NORTH and BTN_WEST instead of vice versa,
                // X and Y would be swapped under the generic EvdevGamepad layout, which means we
                // have to specially map xpad gamepads here.
                .WithKey(input_key_code_alt.BTN_A, (ButtonSouth, DisplayA))
                .WithKey(input_key_code_alt.BTN_B, (ButtonEast, DisplayB))
                .WithKey(input_key_code_alt.BTN_X, (ButtonWest, DisplayX))
                .WithKey(input_key_code_alt.BTN_Y, (ButtonNorth, DisplayY))

                .WithHat(0, Dpad)

                .WithKey(input_key_code.BTN_TL, (LeftShoulder, DisplayLeftBumper))
                .WithKey(input_key_code.BTN_TR, (RightShoulder, DisplayRightBumper))
                .WithAbsButton(input_abs_code.ABS_Z, (LeftTrigger, DisplayLeftTrigger))
                .WithAbsButton(input_abs_code.ABS_RZ, (RightTrigger, DisplayRightTrigger))

                .WithStick(input_abs_code.ABS_X, (LeftStick, DisplayLeftStick))
                .WithStick(input_abs_code.ABS_RX, (RightStick, DisplayRightStick))
                .WithKey(input_key_code.BTN_THUMB_L, (LeftStickPress, DisplayLeftStickPress))
                .WithKey(input_key_code.BTN_THUMB_R, (RightStickPress, DisplayRightStickPress))

                .WithOptionalKey(input_key_code.BTN_GRIP_L, (LeftGrip1, DisplayLeftPaddle1))
                .WithOptionalKey(input_key_code.BTN_GRIP_R, (RightGrip1, DisplayRightPaddle1))
                .WithOptionalKey(input_key_code.BTN_GRIP_L_2, (LeftGrip2, DisplayLeftPaddle2))
                .WithOptionalKey(input_key_code.BTN_GRIP_R_2, (RightGrip2, DisplayRightPaddle2))

                // Gamepad spec specifies this for controllers which can switch between multiple profiles
                // We ignore it since it's not feasible to handle within the input system
                .WithIgnoredAbs(input_abs_code.ABS_PROFILE)

                // xpad reports individual d-pad directions under TRIGGER_HAPPY,
                // regardless of if the regular inputs are mapped as hat axes
                .WithIgnoredKey(input_key_code.BTN_TRIGGER_HAPPY_1)
                .WithIgnoredKey(input_key_code.BTN_TRIGGER_HAPPY_2)
                .WithIgnoredKey(input_key_code.BTN_TRIGGER_HAPPY_3)
                .WithIgnoredKey(input_key_code.BTN_TRIGGER_HAPPY_4)

                // Older versions of xpad report paddles as TRIGGER_HAPPY 5-8
                .WithOptionalKey(input_key_code.BTN_TRIGGER_HAPPY_5, (LeftGrip1, DisplayLeftPaddle1))
                .WithOptionalKey(input_key_code.BTN_TRIGGER_HAPPY_6, (RightGrip1, DisplayRightPaddle1))
                .WithOptionalKey(input_key_code.BTN_TRIGGER_HAPPY_7, (LeftGrip2, DisplayLeftPaddle2))
                .WithOptionalKey(input_key_code.BTN_TRIGGER_HAPPY_8, (RightGrip2, DisplayRightPaddle2));

            EvdevLayoutFinder.RegisterLayout<XpadGamepad>(
                mappings,
                new EvdevDeviceMatcher()
                    .WithDriver(EvdevDefinitions.DriverXpad)
            );

            // Steam virtual gamepads are also covered by this layout
            EvdevLayoutFinder.RegisterLayout<XpadGamepad>(
                mappings,
                new EvdevDeviceMatcher()
                    .WithHardwareIds(0x28DE, 0x11FF)
            );
        }
    }
}
