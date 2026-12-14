#if UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;
using HIDrogen.Devices.LowLevel;

namespace HIDrogen.Imports.Windows
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct XInputState
    {
        public uint packetNumber;
        public XInputGamepad gamepad;
    }

    internal enum XInputCapabilityRequest : uint
    {
        Gamepad = 1,
    }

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
}
#endif
