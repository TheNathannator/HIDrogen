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
    internal class EvdevSteamVirtualController : Gamepad
    {
        public const ushort VendorId = 0x28DE;
        public const ushort ProductId = 0x11FF;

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
            EvdevLayoutFinder.RegisterLayout<EvdevSteamVirtualController>(
                xboxMappings,
                new EvdevDeviceMatcher()
                    .WithHardwareIds(VendorId, ProductId)
            );

            void RegisterDeviceType<TDevice>(SteamDeviceType type, EvdevDeviceMapping mappings)
                where TDevice : InputDevice
            {
                EvdevLayoutFinder.RegisterLayout<EvdevSteamVirtualController>(
                    mappings,
                    new EvdevDeviceMatcher()
                        .WithHardwareIds(VendorId, ProductId)
                        .WithSteamDeviceType(type)
                );
            }

            // Device types
            RegisterDeviceType<EvdevSteamVirtualController>(SteamDeviceType.Unknown, xboxMappings);
            RegisterDeviceType<EvdevSteamVirtualController>(SteamDeviceType.Standard, xboxMappings);
            RegisterDeviceType<EvdevXbox360VirtualController>(SteamDeviceType.Xbox360, xboxMappings);
            RegisterDeviceType<EvdevXboxOneVirtualController>(SteamDeviceType.XboxOne, xboxMappings);
            RegisterDeviceType<EvdevPS3VirtualController>(SteamDeviceType.PS3, psMappings);
            RegisterDeviceType<EvdevPS4VirtualController>(SteamDeviceType.PS4, psMappings);
            RegisterDeviceType<EvdevPS5VirtualController>(SteamDeviceType.PS5, psMappings);
            RegisterDeviceType<EvdevSwitchProVirtualController>(SteamDeviceType.SwitchPro, switchMappings);
            RegisterDeviceType<EvdevJoyConLeftVirtualController>(SteamDeviceType.JoyconLeft, switchMappings);
            RegisterDeviceType<EvdevJoyConRightVirtualController>(SteamDeviceType.JoyconRight, switchMappings);
            RegisterDeviceType<EvdevJoyConPairVirtualController>(SteamDeviceType.JoyconPair, switchMappings);
            RegisterDeviceType<EvdevGamecubeVirtualController>(SteamDeviceType.Gamecube, xboxMappings);
            RegisterDeviceType<EvdevSteamVirtualController>(SteamDeviceType.Steam, xboxMappings);
        }
    }

    // These different layouts are used pretty much solely to change the default display name

    [InputControlLayout(hideInUI = true, displayName = "Xbox 360 Controller")]
    internal sealed class EvdevXbox360VirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "Xbox One Controller")]
    internal sealed class EvdevXboxOneVirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "PlayStation 3 Controller")]
    internal sealed class EvdevPS3VirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "PlayStation 4 Controller")]
    internal sealed class EvdevPS4VirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "PlayStation 5 Controller")]
    internal sealed class EvdevPS5VirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "Switch Pro Controller")]
    internal sealed class EvdevSwitchProVirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "Left Joy-Con")]
    internal sealed class EvdevJoyConLeftVirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "Right Joy-Con")]
    internal sealed class EvdevJoyConRightVirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "Joy-Con Pair")]
    internal sealed class EvdevJoyConPairVirtualController : EvdevSteamVirtualController
    {
    }

    [InputControlLayout(hideInUI = true, displayName = "Gamecube Controller")]
    internal sealed class EvdevGamecubeVirtualController : EvdevSteamVirtualController
    {
    }
}
