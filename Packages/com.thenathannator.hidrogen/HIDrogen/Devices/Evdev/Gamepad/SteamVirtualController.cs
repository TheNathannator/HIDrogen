using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;

namespace HIDrogen.Devices
{
    // Not platform guarded

    using static ControlNames;
    using static DisplayNames;

    [InputControlLayout(hideInUI = true, displayName = "Steam Virtual Controller")]
    internal sealed class SteamVirtualController : Gamepad
    {
        private const ushort kVendorId = 0x28DE;
        private const ushort kProductId = 0x11FF;

        internal static void Initialize()
        {
            // General note: Steam virtual gamepads use BTN_A/B/X/Y for mapping face buttons instead of BTN_SOUTH/EAST/WEST/NORTH

            var xboxMappings = new EvdevDeviceMapping()
                .WithKey(input_key_code.BTN_START, (StartButton, DisplayMenu))
                .WithKey(input_key_code.BTN_SELECT, (SelectButton, DisplayView))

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
                .WithKey(input_key_code.BTN_THUMB_R, (RightStickPress, DisplayRightStickPress));

            var psMappings = new EvdevDeviceMapping()
                .WithKey(input_key_code.BTN_START, (StartButton, DisplayOptions))
                .WithKey(input_key_code.BTN_SELECT, (SelectButton, DisplayShare))

                .WithKey(input_key_code_alt.BTN_A, (ButtonSouth, DisplayCross))
                .WithKey(input_key_code_alt.BTN_B, (ButtonEast, DisplayCircle))
                .WithKey(input_key_code_alt.BTN_X, (ButtonWest, DisplaySquare))
                .WithKey(input_key_code_alt.BTN_Y, (ButtonNorth, DisplayTriangle))

                .WithHat(0, Dpad)

                .WithKey(input_key_code.BTN_TL, (LeftShoulder, DisplayL1))
                .WithKey(input_key_code.BTN_TR, (RightShoulder, DisplayR1))
                .WithAbsButton(input_abs_code.ABS_Z, (LeftTrigger, DisplayL2))
                .WithAbsButton(input_abs_code.ABS_RZ, (RightTrigger, DisplayR2))

                .WithStick(input_abs_code.ABS_X, (LeftStick, DisplayLeftStick))
                .WithStick(input_abs_code.ABS_RX, (RightStick, DisplayRightStick))
                .WithKey(input_key_code.BTN_THUMB_L, (LeftStickPress, DisplayL3))
                .WithKey(input_key_code.BTN_THUMB_R, (RightStickPress, DisplayR3));

            var switchMappings = new EvdevDeviceMapping()
                .WithKey(input_key_code.BTN_START, (StartButton, DisplayPlus))
                .WithKey(input_key_code.BTN_SELECT, (SelectButton, DisplayMinus))

                // Steam automatically swaps face buttons, so we need to un-swap them
                .WithKey(input_key_code_alt.BTN_B, (ButtonSouth, DisplayB))
                .WithKey(input_key_code_alt.BTN_A, (ButtonEast, DisplayA))
                .WithKey(input_key_code_alt.BTN_Y, (ButtonWest, DisplayY))
                .WithKey(input_key_code_alt.BTN_X, (ButtonNorth, DisplayX))

                .WithHat(0, Dpad)

                .WithKey(input_key_code.BTN_TL, (LeftShoulder, DisplayL))
                .WithKey(input_key_code.BTN_TR, (RightShoulder, DisplayR))
                .WithAbsButton(input_abs_code.ABS_Z, (LeftTrigger, DisplayZL))
                .WithAbsButton(input_abs_code.ABS_RZ, (RightTrigger, DisplayZR))

                .WithStick(input_abs_code.ABS_X, (LeftStick, DisplayLeftStick))
                .WithStick(input_abs_code.ABS_RX, (RightStick, DisplayRightStick))
                .WithKey(input_key_code.BTN_THUMB_L, (LeftStickPress, DisplayLeftStickPress))
                .WithKey(input_key_code.BTN_THUMB_R, (RightStickPress, DisplayRightStickPress));

            // Default layout
            EvdevLayoutFinder.RegisterLayout<SteamVirtualController>(
                xboxMappings,
                new EvdevDeviceMatcher()
                    .WithHardwareIds(kVendorId, kProductId)
            );

            // Device types
            var deviceTypes = new (SteamDeviceType type, EvdevDeviceMapping mappings, string displayName)[]
            {
                (SteamDeviceType.Unknown, xboxMappings, "Steam Virtual Controller"),
                (SteamDeviceType.Standard, xboxMappings, "Steam Virtual Controller"),
                (SteamDeviceType.Xbox360, xboxMappings, "Xbox 360 Controller"),
                (SteamDeviceType.XboxOne, xboxMappings, "Xbox One Controller"),
                (SteamDeviceType.PS3, psMappings, "PlayStation 3 Controller"),
                (SteamDeviceType.PS4, psMappings, "PlayStation 4 Controller"),
                (SteamDeviceType.PS5, psMappings, "PlayStation 5 Controller"),
                (SteamDeviceType.SwitchPro, switchMappings, "Switch Pro Controller"),
                (SteamDeviceType.JoyconLeft, switchMappings, "Left Joy-Con"),
                (SteamDeviceType.JoyconRight, switchMappings, "Right Joy-Con"),
                (SteamDeviceType.JoyconPair, switchMappings, "Joy-Con Pair"),
                (SteamDeviceType.Gamecube, xboxMappings, "Gamecube Controller"),
                (SteamDeviceType.Steam, xboxMappings, "Steam Controller"),
            };
            foreach (var (type, mappings, displayName) in deviceTypes)
            {
                EvdevLayoutFinder.RegisterLayout<SteamVirtualController>(
                    mappings,
                    new EvdevDeviceMatcher()
                        .WithHardwareIds(kVendorId, kProductId)
                        .WithSteamDeviceType(type),
                    settings: new EvdevLayoutSettings()
                    {
                        displayName = displayName,
                    }
                );
            }
        }
    }
}
