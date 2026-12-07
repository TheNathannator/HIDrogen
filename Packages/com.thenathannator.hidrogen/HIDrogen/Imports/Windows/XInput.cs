using System;
using System.Runtime.InteropServices;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace HIDrogen.Imports.Windows
{
    [Flags]
    internal enum XInputButton : ushort
    {
        DpadUp = 0x0001,
        DpadDown = 0x0002,
        DpadLeft = 0x0004,
        DpadRight = 0x0008,
        Start = 0x0010,
        Back = 0x0020,
        LeftThumb = 0x0040,
        RightThumb = 0x0080,
        LeftShoulder = 0x0100,
        RightShoulder = 0x0200,
        Guide = 0x0400,
        Sync = 0x0800,
        A = 0x1000,
        B = 0x2000,
        X = 0x4000,
        Y = 0x8000
    }

    [Serializable]
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct XInputGamepad : IInputStateTypeInfo
    {
        public FourCC format => XInputDefinitions.InputFormat;

        [InputControl(name = "dpad", layout = "Dpad", format = "BIT", sizeInBits = 4, bit = 0, displayName = "D-Pad")]
        [InputControl(name = "dpad/up", bit = 0)]
        [InputControl(name = "dpad/down", bit = 1)]
        [InputControl(name = "dpad/left", bit = 2)]
        [InputControl(name = "dpad/right", bit = 3)]

        [InputControl(name = "start", layout = "Button", format = "BIT", bit = 4, displayName = "Menu", usage = "Menu")]
        [InputControl(name = "select", layout = "Button", format = "BIT", bit = 5, displayName = "View")]
        [InputControl(name = "leftStickPress", layout = "Button", format = "BIT", bit = 6, displayName = "Left Stick Press")]
        [InputControl(name = "rightStickPress", layout = "Button", format = "BIT", bit = 7, displayName = "Right Stick Press")]

        [InputControl(name = "leftShoulder", layout = "Button", format = "BIT", bit = 8, displayName = "Left Bumper")]
        [InputControl(name = "rightShoulder", layout = "Button", format = "BIT", bit = 9, displayName = "Right Bumper")]

        [InputControl(name = "buttonSouth", layout = "Button", format = "BIT", bit = 12, displayName = "A")]
        [InputControl(name = "buttonEast", layout = "Button", format = "BIT", bit = 13, displayName = "B")]
        [InputControl(name = "buttonWest", layout = "Button", format = "BIT", bit = 14, displayName = "X")]
        [InputControl(name = "buttonNorth", layout = "Button", format = "BIT", bit = 15, displayName = "Y")]
        public XInputButton buttons;

        [InputControl(name = "leftTrigger", layout = "IntButton", format = "BYTE", parameters = "minValue=0x00,maxValue=0xFF", displayName = "Left Trigger")]
        public byte leftTrigger;

        [InputControl(name = "rightTrigger", layout = "IntButton", format = "BYTE", parameters = "minValue=0x00,maxValue=0xFF", displayName = "Right Trigger")]
        public byte rightTrigger;

        [InputControl(name = "leftStick", layout = "Stick", format = "VC2S", displayName = "Left Stick")]
        [InputControl(name = "leftStick/x", offset = 0, layout = "IntAxis", format = "SHRT", parameters = "minValue=-32768,maxValue=32767,zeroPoint=0")]
        [InputControl(name = "leftStick/left", offset = 0, layout = "IntButton", format = "SHRT", parameters = "minValue=0,maxValue=-32768")]
        [InputControl(name = "leftStick/right", offset = 0, layout = "IntButton", format = "SHRT", parameters = "minValue=0,maxValue=32767")]
        // These must be placed up here, otherwise a stack overflow will occur when building the layout
        [InputControl(name = "leftStick/y", offset = 2, layout = "IntAxis", format = "SHRT", parameters = "minValue=-32768,maxValue=32767,zeroPoint=0")]
        [InputControl(name = "leftStick/up", offset = 2, layout = "IntButton", format = "SHRT", parameters = "minValue=0,maxValue=32767")]
        [InputControl(name = "leftStick/down", offset = 2, layout = "IntButton", format = "SHRT", parameters = "minValue=0,maxValue=-32768")]
        public short leftStickX;
        public short leftStickY;

        [InputControl(name = "rightStick", layout = "Stick", format = "VC2S", displayName = "Right Stick")]
        [InputControl(name = "rightStick/x", offset = 0, layout = "IntAxis", format = "SHRT", parameters = "minValue=-32768,maxValue=32767,zeroPoint=0")]
        [InputControl(name = "rightStick/left", offset = 0, layout = "IntButton", format = "SHRT", parameters = "minValue=0,maxValue=-32768")]
        [InputControl(name = "rightStick/right", offset = 0, layout = "IntButton", format = "SHRT", parameters = "minValue=0,maxValue=32767")]
        // These must be placed up here, otherwise a stack overflow will occur when building the layout
        [InputControl(name = "rightStick/y", offset = 2, layout = "IntAxis", format = "SHRT", parameters = "minValue=-32768,maxValue=32767,zeroPoint=0")]
        [InputControl(name = "rightStick/up", offset = 2, layout = "IntButton", format = "SHRT", parameters = "minValue=0,maxValue=32767")]
        [InputControl(name = "rightStick/down", offset = 2, layout = "IntButton", format = "SHRT", parameters = "minValue=0,maxValue=-32768")]
        public short rightStickX;
        public short rightStickY;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct XInputState
    {
        public uint packetNumber;
        public XInputGamepad gamepad;
    }

    [Serializable]
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct XInputVibration
    {
        public ushort leftMotor;
        public ushort rightMotor;
    }

    internal enum XInputDeviceType : byte
    {
        Gamepad = 1,
    }

    internal enum XInputDeviceSubType : byte
    {
        Unknown = 0,
        Gamepad = 1,
        Wheel = 2,
        ArcadeStick = 3,
        FlightStick = 4,
        DancePad = 5,
        Guitar = 6,
        GuitarAlternate = 7,
        DrumKit = 8,
        StageKit = 9,
        GuitarBass = 11,
        ProKeyboard = 15,
        ArcadePad = 19,
        DJTurntable = 23,
        ProGuitar = 25,
    }

    [Flags]
    internal enum XInputDeviceFlags : ushort
    {
        ForceFeedback = 0x01,
        Wireless = 0x02,
        Voice = 0x04,
        PluginModules = 0x08,
        NoNavigation = 0x10,
    }

    [Serializable]
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct XInputCapabilities
    {
        public XInputDeviceType type;
        public XInputDeviceSubType subType;
        public XInputDeviceFlags flags;
        public XInputGamepad gamepad;
        public XInputVibration vibration;
    }

    [Serializable]
    internal struct XInputDescriptionCapabilities
    {
        public uint userIndex;
        public XInputDeviceType type;
        public XInputDeviceSubType subType;
        public XInputDeviceFlags flags;
        public XInputGamepad gamepad;
        public XInputVibration vibration;
    }

    internal enum XInputCapabilityRequest : uint
    {
        Gamepad = 1,
    }

    // Constants always provided for other places to use
    internal static class XInputDefinitions
    {
        public const string InterfaceName = "XInput";
        public static readonly FourCC InputFormat = new FourCC('X', 'I', 'N', 'P');
    }

#if UNITY_STANDALONE_WIN
    internal class XInput
    {
        public const uint MaxCount = 4;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate Win32Error XInputGetState(
            uint UserIndex,
            out XInputState State
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate Win32Error XInputSetState(
            uint UserIndex,
            in XInputVibration Vibration
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate Win32Error XInputGetCapabilities(
            uint UserIndex,
            XInputCapabilityRequest Flags,
            out XInputCapabilities Capabilities
        );

        private LowLevel.NativeLibrary m_Library;

        private XInputGetState m_GetState;
        private XInputSetState m_SetState;
        private XInputGetCapabilities m_GetCapabilities;

        public XInput()
        {
            if (!LowLevel.NativeLibrary.TryLoad("xinput1_4.dll", out m_Library) &&
                !LowLevel.NativeLibrary.TryLoad("xinput1_3.dll", out m_Library))
            {
                // We don't attempt for xinput9_1_0.dll here, as that will only report devices as gamepads
                throw new DllNotFoundException("Failed to load XInput!");
            }

            m_GetState = m_Library.GetExport<XInputGetState>("XInputGetState");
            m_SetState = m_Library.GetExport<XInputSetState>("XInputSetState");
            m_GetCapabilities = m_Library.GetExport<XInputGetCapabilities>("XInputGetCapabilities");
        }

        public void Dispose()
        {
            m_GetState = null;
            m_SetState = null;
            m_GetCapabilities = null;

            m_Library?.Dispose();
            m_Library = null;
        }

        public Win32Error GetState(
            uint UserIndex,
            out XInputState State
        )
        {
            var getState = m_GetState;
            if (getState != null)
                return getState(UserIndex, out State);

            State = default;
            return Win32Error.ERROR_DEVICE_NOT_CONNECTED;
        }

        public Win32Error SetState(
            uint UserIndex,
            in XInputVibration Vibration
        )
        {
            var setState = m_SetState;
            if (setState != null)
                return setState(UserIndex, Vibration);

            return Win32Error.ERROR_DEVICE_NOT_CONNECTED;
        }

        public Win32Error GetCapabilities(
            uint UserIndex,
            XInputCapabilityRequest Flags,
            out XInputCapabilities Capabilities
        )
        {
            var getCapabilities = m_GetCapabilities;
            if (getCapabilities != null)
                return getCapabilities(UserIndex, Flags, out Capabilities);

            Capabilities = default;
            return Win32Error.ERROR_DEVICE_NOT_CONNECTED;
        }
    }
#endif

    internal static class XInputExtensions
    {
        public static void SetFlag(ref this XInputDeviceFlags flags, XInputDeviceFlags flag, bool set)
        {
            if (set)
            {
                flags |= flag;
            }
            else
            {
                flags &= ~flag;
            }
        }
    }
}