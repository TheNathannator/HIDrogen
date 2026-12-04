using System;
using HIDrogen.Imports.Linux;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.Utilities;

namespace HIDrogen.Devices.LowLevel
{
    // Intentionally public and not platform guarded, for other packages to reference.

    public enum EvdevSteamDeviceType
    {
        Unknown,
        Standard,
        Xbox360,
        XboxOne,
        PS3,
        PS4,
        PS5,
        SwitchPro,
        JoyconLeft,
        JoyconRight,
        JoyconPair,
        Gamecube,
        Steam,
    }

    [Serializable]
    public struct EvdevSupportedAbs
    {
        public input_abs_code code;
        public input_absinfo info;
    }

    [Serializable]
    public struct EvdevCapabilities
    {
        public string driver;

        public input_bus_type busType;
        public int vendorId;
        public int productId;

        // TODO: Not the biggest fan of stuffing device-specific data in here
        // But, there's also not really any harm in doing so... just feels hacky
        public byte xusbSubtype;

        public byte santrollerSubtype;
        public byte santrollerCapabilities;

        public EvdevSteamDeviceType steamDeviceType;

        public input_key_code[] supportedKeys;
        public EvdevSupportedAbs[] supportedAbs;
        public input_rel_code[] supportedRel;

        internal InputDeviceMatcher ApplyToMatcher(InputDeviceMatcher matcher)
        {
            return matcher
                .WithCapability("driver", driver)
                .WithCapability("busType", (int)busType)
                .WithCapability("vendorId", vendorId)
                .WithCapability("productId", productId)
                .WithCapability("xusbSubtype", (int)xusbSubtype)
                .WithCapability("santrollerSubtype", (int)santrollerSubtype)
                .WithCapability("santrollerCapabilities", (int)santrollerCapabilities)
                .WithCapability("steamDeviceType", (int)steamDeviceType);

            // Supported inputs are not matched against for simplicity
        }
    }

    public static class EvdevDefinitions
    {
        public const string InterfaceName = "Evdev";
        public static readonly FourCC InputFormat = new FourCC('E', 'V', 'D', 'V');

        public const string DriverHidGeneric = "hid-generic";
        public const string DriverHidSteam = "hid-steam";
        public const string DriverPlaystation = "playstation";
        public const string DriverSony = "sony";
        public const string DriverWiimote = "wiimote";
        public const string DriverXpad = "xpad";

        // xone has a separate driver for each GIP device class
        public const string DriverXoneMadCatzStratocaster = "xone-gip-madcatz-strat";
        public const string DriverXonePdpJaguar = "xone-gip-pdp-jaguar";
        public const string DriverXoneMadCatzDrumkit = "xone-gip-madcatz-glam";
    }
}
