#if UNITY_STANDALONE_LINUX
using System;
using System.Collections.Generic;
using System.IO;
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;
using HIDrogen.Imports.Windows;
using HIDrogen.Utilities;

namespace HIDrogen.Backend.Linux
{
    /// <summary>
    /// Filters out devices which should not be handled by the input system on Linux.
    /// </summary>
    internal class LinuxDeviceFilter : ICustomInputService
    {
        // Many parts of this class are adapted from SDL for maximum compatibility.
        // Source links will be provided where relevant.

        // Name disallow lists
        // https://github.com/libsdl-org/SDL/blob/af65db009709c9e146052b8734dd2864949fcd5f/src/joystick/SDL_gamepad.c#L193

        private static readonly string[] s_DisallowedNameBeginnings =
        {
            // The Google Pixel fingerprint sensor, as well as other fingerprint sensors, reports itself as a joystick
            "uinput-",

            // The IR receiver on the NVIDIA Shield TV
            "gpio_ir_recv",

            "Mouse ", // "Mouse passthrough"
        };

        private static readonly string[] s_DisallowedNameEndings =
        {
            " Motion Sensors", // Don't treat the PS3 and PS4 motion controls as a separate gamepad
            " IMU",            // Don't treat the Nintendo IMU as a separate gamepad
            " Touchpad",       // "Sony Interactive Entertainment DualSense Wireless Controller Touchpad"

            // Don't treat the Wii extension controls as a separate gamepad
            " Accelerometer",
            " IR",
            " Motion Plus",
            " Nunchuk",

            " Pen",              // "Wacom One by Wacom S Pen"
            " Finger",           // "Wacom HID 495F Finger"
            " Consumer Control", // "PG-9083S Consumer Control"
            " System Control",   // "hid-over-i2c 0107 System Control"
        };

        private static readonly string[] s_DisallowedNamePhrases =
        {
            "Synaptics ", // "Synaptics TM2768-001", "SynPS/2 Synaptics TouchPad"
            "Trackpad",   
            "Clickpad",   
            // "Usb Keyboard Usb Keyboard Consumer Control", "Framework Laptop 16 Keyboard Module - ISO System Control"
            " Keyboard",  
            " Laptop ",    // "Framework Laptop 16 Numpad Module System Control"
            " LED ",       // "ASRock LED Controller"
            " Thelio ",    // "System76 Thelio Io 2"
        };

        // Devices that are detected as a joystick by udev, but which aren't joysticks
        // https://github.com/libsdl-org/SDL/blob/af65db009709c9e146052b8734dd2864949fcd5f/src/joystick/SDL_joystick.c#L362
        // Also includes the latest entries from the original https://github.com/denilsonsa/udev-joystick-blacklist

        private static readonly HashSet<ushort> s_BannedVendorIds = new HashSet<ushort>()
        {
            0x0531, // Wacom
            0x056A, // Wacom
            0x3434, // Keychron
        };

        private static readonly HashSet<uint> s_BannedHwids = new HashSet<uint>()
        {
            // Microsoft Microsoft Wireless Optical Desktop® 2.10
            // Microsoft Wireless Desktop - Comfort Edition
            HWID(0x045E, 0x009D),

            // Microsoft Microsoft® Digital Media Pro Keyboard
            // Microsoft Corp. Digital Media Pro Keyboard
            HWID(0x045E, 0x00B0),

            // Microsoft Microsoft® Digital Media Keyboard
            // Microsoft Corp. Digital Media Keyboard 1.0A
            HWID(0x045E, 0x00B4),

            // Microsoft Microsoft® Digital Media Keyboard 3000
            HWID(0x045E, 0x0730),

            // Microsoft Microsoft® 2.4GHz Transceiver v6.0
            // Microsoft Microsoft® 2.4GHz Transceiver v8.0
            // Microsoft Corp. Nano Transceiver v1.0 for Bluetooth
            // Microsoft Wireless Mobile Mouse 1000
            // Microsoft Wireless Desktop 3000
            HWID(0x045E, 0x0745),

            // Microsoft® SideWinder(TM) 2.4GHz Transceiver
            HWID(0x045E, 0x0748),

            // Microsoft Corp. Wired Keyboard 600
            HWID(0x045E, 0x0750),

            // Microsoft Corp. Sidewinder X4 keyboard
            HWID(0x045E, 0x0768),

            // Microsoft Corp. Arc Touch Mouse Transceiver
            HWID(0x045E, 0x0773),

            // Microsoft® 2.4GHz Transceiver v9.0
            // Microsoft® Nano Transceiver v2.1
            // Microsoft Sculpt Ergonomic Keyboard (5KV-00001)
            HWID(0x045E, 0x07A5),

            // Microsoft® Nano Transceiver v1.0
            // Microsoft Wireless Keyboard 800
            HWID(0x045E, 0x07B2),

            // Microsoft® Nano Transceiver v2.0
            HWID(0x045E, 0x0800),

            HWID(0x046B, 0xFF10), // American Megatrends Inc. Virtual Keyboard and Mouse

            HWID(0x046D, 0xC30A), // Logitech, Inc. iTouch Composite keboard

            HWID(0x04D9, 0x8008), // OBINLB USB-HID Keyboard (Anne Pro II)
            HWID(0x04D9, 0x8009), // OBINS ANNE PRO 2 keyboard (Holtek Semiconductor USB-HID Keyboard)
            HWID(0x04D9, 0xA0DF), // Tek Syndicate Mouse (E-Signal USB Gaming Mouse)
            HWID(0x04D9, 0xA292), // OBINLB USB-HID Keyboard (Anne Pro II)
            HWID(0x04D9, 0xA293), // OBINLB USB-HID Keyboard (Anne Pro II)

            HWID(0x04F2, 0xA13C), // HP Deluxe Webcam KQ246AA

            HWID(0x09DA, 0x054F), // A4 Tech Co., G7 750 mouse
            HWID(0x09DA, 0x1410), // A4 Tech Co., Ltd Bloody AL9 mouse
            HWID(0x09DA, 0x3043), // A4 Tech Co., Ltd Bloody R8A Gaming Mouse
            HWID(0x09DA, 0x31B5), // A4 Tech Co., Ltd Bloody TL80 Terminator Laser Gaming Mouse
            HWID(0x09DA, 0x3997), // A4 Tech Co., Ltd Bloody RT7 Terminator Wireless
            HWID(0x09DA, 0x3F8B), // A4 Tech Co., Ltd Bloody V8 mouse
            HWID(0x09DA, 0x51F4), // Modecom MC-5006 Keyboard
            HWID(0x09DA, 0x5589), // A4 Tech Co., Ltd Terminator TL9 Laser Gaming Mouse
            HWID(0x09DA, 0x7B22), // A4 Tech Co., Ltd Bloody V5
            HWID(0x09DA, 0x7F2D), // A4 Tech Co., Ltd Bloody R3 mouse
            HWID(0x09DA, 0x8090), // A4 Tech Co., Ltd X-718BK Oscar Optical Gaming Mouse
            HWID(0x09DA, 0x9033), // A4 Tech Co., X7 X-705K
            HWID(0x09DA, 0x9066), // A4 Tech Co., Sharkoon Fireglider Optical
            HWID(0x09DA, 0x9090), // A4 Tech Co., Ltd XL-730K / XL-750BK / XL-755BK Laser Mouse
            HWID(0x09DA, 0x90C0), // A4 Tech Co., Ltd X7 G800V keyboard
            HWID(0x09DA, 0xF012), // A4 Tech Co., Ltd Bloody V7 mouse
            HWID(0x09DA, 0xF32A), // A4 Tech Co., Ltd Bloody B540 keyboard
            HWID(0x09DA, 0xF613), // A4 Tech Co., Ltd Bloody V2 mouse
            HWID(0x09DA, 0xF624), // A4 Tech Co., Ltd Bloody B120 Keyboard

            // ROG "gamepad mice"
            // Normally these are toggleable, but for simplicity we always ban then
            // https://github.com/libsdl-org/SDL/blob/af65db009709c9e146052b8734dd2864949fcd5f/src/joystick/SDL_joystick.c#L539
            HWID(0x0B05, 0x18E3), // ROG Chakram (wired) Mouse
            HWID(0x0B05, 0x18E5), // ROG Chakram (wireless) Mouse
            HWID(0x0B05, 0x1906), // ROG Pugio II
            HWID(0x0B05, 0x1958), // ROG Chakram Core Mouse
            HWID(0x0B05, 0x1A18), // ROG Chakram X (wired) Mouse
            HWID(0x0B05, 0x1A1A), // ROG Chakram X (wireless) Mouse
            HWID(0x0B05, 0x1A1C), // ROG Chakram X (Bluetooth) Mouse

            HWID(0x0C45, 0x800A), // Ilebygo Mini Wireless Keyboard Mouse Touchpad Combo

            // "Speedy Industrial Supplies" mouse incorrectly named "OSA Express Network card"
            // Potentially also called "Hiraliy" or "Hiraly".
            HWID(0x1017, 0x2003),

            HWID(0x1532, 0x0266), // Razer Huntsman V2 Analog, non-functional DInput device
            HWID(0x1532, 0x0282), // Razer Huntsman Mini Analog, non-functional DInput device

            HWID(0x16C0, 0x04D0), // Corsair STRAFE RGB Gaming Keyboard

            HWID(0x17EF, 0x608C), // LiteOn Lenovo Calliope USB Keyboard

            HWID(0x1B1C, 0x1B09), // Corsair Vengeance K70R keyboard
            HWID(0x1B1C, 0x1B2D), // Corsair Gaming K95 RGB PLATINUM Keyboard
            HWID(0x1B1C, 0x1B2D), // Corsair Gaming K95 RGB PLATINUM Keyboard
            HWID(0x1B1C, 0x1B2E), // Corsair Gaming M65 Pro RGB Mouse
            HWID(0x1B1C, 0x1B2E), // Corsair Gaming M65 Pro RGB Mouse
            HWID(0x1B1C, 0x1B2F), // Corsair Sabre RGB gaming mouse
            HWID(0x1B1C, 0x1B3C), // Corsair Harpoon RGB gaming mouse

            // August PCR450 Air Mouse/Remote
            // August PCR500 Air Mouse and Keyboard (Xenta, Freeway Technology)
            // Xenta [T3] 2.4GHz and IR Air Mouse Remote Control
            HWID(0x1D57, 0xAD03),

            HWID(0x1E7D, 0x2DCB), // Roccat Kone Pure SE(L) Mouse
            HWID(0x1E7D, 0x2E4A), // Roccat Tyon Mouse

            HWID(0x20A0, 0x422D), // Winkeyless.kr Keyboards

            HWID(0x2516, 0x001F), // Cooler Master Storm Mizar Mouse
            HWID(0x2516, 0x0028), // Cooler Master Storm Alcor Mouse

            HWID(0x256C, 0x006D), // Huion Tablet_GS1331, Huion Tablet_GS1331 Touch Strip
            HWID(0x256C, 0x006E), // Huion Tablet Kamvas Pro 22, Huion Tablet Kamvas Pro 22 Touch Strip

            HWID(0x26CE, 0x01A2), // ASRock LED Controller

            HWID(0x3233, 0x0009), // Ducky Feather mouse
            HWID(0x3233, 0x000B), // Ducky Secret M Retro mouse
            HWID(0x3233, 0x000D), // Ducky One 3 Pro RGB mouse
            HWID(0x3233, 0x000F), // Ducky 75% ANSI keyboard
            HWID(0x3233, 0x0015), // Ducky One 3 Pro Mini RGB mouse
            HWID(0x3233, 0x0019), // Ducky One X Wireless keyboard
            HWID(0x3233, 0x001A), // Ducky One X 2.4GHz
            HWID(0x3233, 0x001D), // Ducky One X Mini Wireless keyboard
            HWID(0x3233, 0x1011), // Ducky One 3 mouse
            HWID(0x3233, 0x1012), // Ducky Origin keyboard
            HWID(0x3233, 0x1311), // Ducky One 3 RGB keyboard
            HWID(0x3233, 0x1311), // Ducky One 3 RGB keyboard
            HWID(0x3233, 0x5311), // Ducky One 3 SF RGB keyboard
            HWID(0x3233, 0x6301), // Ducky One2 Mini RGB keyboard
            HWID(0x3233, 0x6311), // Ducky One 3 Mini RGB keyboard
            HWID(0x3233, 0x8011), // Ducky One 3 TKL keyboard
            HWID(0x3233, 0x8311), // Ducky One 3 TKL RGB keyboard

            HWID(0x3297, 0x1969), // ZSA Technology Labs Moonlander Mark I keyboard
            HWID(0x3297, 0x1977), // ZSA Technology Labs Voyager keyboard
            HWID(0x3297, 0x2010), // ZSA Technology Labs Ergodox EZ mouse
            HWID(0x3297, 0x4974), // ZSA Technology Labs Ergodox EZ mouse
            HWID(0x3297, 0x4975), // ZSA Technology Labs Ergodox EZ keyboard
            HWID(0x3297, 0x4976), // ZSA Technology Labs Ergodox EZ mouse
            HWID(0x3297, 0xC6CE), // ZSA Technology Labs Planck EZ keyboard
            HWID(0x3297, 0xC6CF), // ZSA Technology Labs Planck EZ Glow keyboard
        };

        private static readonly HashSet<uint> s_BannedUsbHwids = new HashSet<uint>()
        {
            // USB charging only
            // https://github.com/libsdl-org/SDL/blob/af65db009709c9e146052b8734dd2864949fcd5f/src/joystick/SDL_joystick.c#L4700
            HWID(0x0e6f, 0x0186), // PDP Afterglow Wireless Switch Controller
            HWID(0x0e6f, 0x018a), // PDP REALMz Wireless Controller for Switch
            HWID(0x0e6f, 0x0193), // Turtle Beach Rematch Wireless Controller for Nintendo Switch 2
            HWID(0x0e6f, 0x0195), // Turtle Beach Afterglow Wireless Controller for Switch 2
            HWID(0x20d6, 0x0002), // PowerA Enhanced Wireless Controller for Nintendo Switch
        };

        // Hardware IDs which should always be handled by the input system,
        // regardless of whether a virtual device is handling them

        private static readonly HashSet<uint> s_ForceAllowedHwids = new HashSet<uint>()
        {
            // Wii
            HWID(0x057E, 0x0306), // Standard
            HWID(0x057E, 0x0330), // Motion Plus Inside

            // Santroller
            HWID(0x1209, 0x2882), // V1
            HWID(0x1209, 0x2883), // V2

            // Instruments
            // https://github.com/libsdl-org/SDL/blob/af65db009709c9e146052b8734dd2864949fcd5f/src/joystick/SDL_joystick.c#L652
            // https://github.com/libsdl-org/SDL/blob/af65db009709c9e146052b8734dd2864949fcd5f/src/joystick/SDL_joystick.c#L683

            HWID(0x0314, 0x0830), // PC Guitar Praise guitar

            // MadCatz
            HWID(0x0738, 0x02A6), // Xbox 360 Wireless Rock Band Guitar (xpad)
            HWID(0x0738, 0x02AB), // Xbox 360 Wireless Precision Bass Guitar (xpad)
            HWID(0x0738, 0x4161), // Xbox One Stratocaster Guitar
            HWID(0x0738, 0x4164), // Xbox One Rock Band 4 Wireless Legacy Adapter
            HWID(0x0738, 0x4262), // Xbox One Rock Band 4 Drumkit
            HWID(0x0738, 0x8261), // PS4 Stratocaster Guitar
            HWID(0x0738, 0x8262), // PS4 Rock Band 4 Drumkit
            HWID(0x0738, 0x9806), // Xbox 360 Precision Bass Guitar

            // PDP
            HWID(0x0E6F, 0x0170), // Xbox Jaguar Guitar
            HWID(0x0E6F, 0x0171), // Xbox Rock Band 4 Drumkit
            HWID(0x0E6F, 0x0173), // PS4 Jaguar Guitar
            HWID(0x0E6F, 0x0174), // PS4 Rock Band 4 Drumkit
            HWID(0x0E6F, 0x0175), // Xbox Rock Band 4 Wired Legacy Adapter
            HWID(0x0E6F, 0x0248), // Xbox Riffmaster Guitar
            HWID(0x0E6F, 0x0249), // PS5 Riffmaster Guitar
            HWID(0x0E6F, 0x024A), // PS4 Riffmaster Guitar

            // Licensed for PS3
            HWID(0x12BA, 0x0100), // PS3 Guitar Hero Guitar
            HWID(0x12BA, 0x0120), // PS3 Guitar Hero Drums
            HWID(0x12BA, 0x0140), // PS3 DJ Hero Turntable
            HWID(0x12BA, 0x0200), // PS3 Rock Band Guitar
            HWID(0x12BA, 0x0210), // PS3 Rock Band Drums
            HWID(0x12BA, 0x0218), // PS3 Rock Band Midi Pro Adapter - Drums Mode
            HWID(0x12BA, 0x074B), // PS3 / Wii U Guitar Hero Live Guitar
            HWID(0x12BA, 0x2330), // PS3 Rock Band Pro Keyboard
            HWID(0x12BA, 0x2338), // PS3 Rock Band MIDI Pro Adapter - Keys Mode
            HWID(0x12BA, 0x2430), // PS3 Rock Band 17-Fret Pro Guitar
            HWID(0x12BA, 0x2438), // PS3 Rock Band MIDI Pro Adapter - 17-Fret Guitar Mode
            HWID(0x12BA, 0x2530), // PS3 Rock Band 22-Fret Pro Guitar
            HWID(0x12BA, 0x2538), // PS3 Rock Band MIDI Pro Adapter - 22-Fret Guitar Mode

            // RedOctane
            HWID(0x1430, 0x02A7), // Xbox 360 Wireless Guitar Hero Guitar (xpad)
            HWID(0x1430, 0x02A8), // Xbox 360 Wireless Guitar Hero Drums (xpad)
            HWID(0x1430, 0x0705), // Xbox 360 Kiosk Guitar Hero 5 Guitar
            HWID(0x1430, 0x070B), // Xbox 360 Kiosk Guitar Hero Live Guitar
            HWID(0x1430, 0x079B), // Xbox One Guitar Hero Live Guitar
            HWID(0x1430, 0x07BB), // PS4 Guitar Hero Live Guitar
            HWID(0x1430, 0x0805), // Xbox 360 Kiosk Guitar Hero 5 / Band Hero Drums
            HWID(0x1430, 0x4734), // Xbox 360 Kiosk Guitar Hero World Tour Guitar
            HWID(0x1430, 0x4748), // Xbox 360 Guitar Hero X-plorer Guitar
            HWID(0x1430, 0x474C), // PC Guitar Hero World Tour Guitar

            // Harmonix
            HWID(0x1BAD, 0x0003), // Xbox 360 Rock Band 1 Drumkit
            HWID(0x1BAD, 0x0004), // Wii Rock Band 1 Guitar
            HWID(0x1BAD, 0x0005), // Wii Rock Band 1 Drums
            HWID(0x1BAD, 0x0130), // Xbox 360 ION Drum Rocker
            HWID(0x1BAD, 0x02A6), // Xbox 360 Wireless Rock Band Guitar (xpad)
            HWID(0x1BAD, 0x02AB), // Xbox 360 Wireless Rock Band P-Bass Guitar (xpad)
            HWID(0x1BAD, 0x3010), // Wii Rock Band 2/3 Guitar
            HWID(0x1BAD, 0x3110), // Wii Rock Band 2/3 Drums
            HWID(0x1BAD, 0x3138), // Wii Rock Band Midi Pro Adapter - Drums Mode
            HWID(0x1BAD, 0x3330), // Wii Rock Band Pro Keyboard
            HWID(0x1BAD, 0x3338), // Wii Rock Band MIDI Pro Adapter - Keys Mode
            HWID(0x1BAD, 0x3430), // Wii Rock Band 17-Fret Pro Guitar
            HWID(0x1BAD, 0x3438), // Wii Rock Band MIDI Pro Adapter - 17-Fret Guitar Mode
            HWID(0x1BAD, 0x3530), // Wii Rock Band 22-Fret Pro Guitar
            HWID(0x1BAD, 0x3538), // Wii Rock Band MIDI Pro Adapter - 22-Fret Guitar Mode

            // HWID(0x1CCF, 0x1030), // Konami GITADORA Guitar Controller Premium Model

            // HWID(0x2068, 0x0001), // Power Gig Guitar
            // HWID(0x2068, 0x0002), // Power Gig Drums

            // CRKD
            HWID(0x3651, 0x1500), // PS4 Wired Cherry/Black SG Guitar
            HWID(0x3651, 0x1600), // PS5 Wired Cherry/Black SG Guitar
            HWID(0x3651, 0x2200), // Xbox/PC1 Guitar (v2)
            HWID(0x3651, 0x4161), // Xbox Guitar (v1)
            HWID(0x3651, 0x8200), // PC Wired Blue SG Guitar
            HWID(0x3651, 0x8210), // PC Wireless Blue SG Guitar
            HWID(0x3651, 0x5500), // PS4 Wireless Cherry/Black SG Guitar
            HWID(0x3651, 0x5600), // PS5 Wireless Cherry/Black SG Guitar
            HWID(0x3651, 0x8500), // PS4 Wired Blue SG Guitar
            HWID(0x3651, 0x8510), // PS4 Wireless Blue SG Guitar
            HWID(0x3651, 0x8600), // PS5 Wired Blue SG Guitar
            HWID(0x3651, 0x8610), // PS5 Wireless Blue SG Guitar

            // RedOctane Games
            HWID(0x3958, 0x4161), // Xbox/PC1 Kramer
            HWID(0x3958, 0x5500), // PS4 Kramer
            HWID(0x3958, 0x5600), // PS5 Kramer
            HWID(0x3958, 0xD300), // Xbox Drumkit
            HWID(0x3958, 0xD500), // PS4 Drumkit
            HWID(0x3958, 0xD600), // PS5 Drumkit
        };

        private static readonly HashSet<XInputDeviceSubType> s_ForceAllowedXusbSubtypes = new HashSet<XInputDeviceSubType>()
        {
            XInputDeviceSubType.Guitar,
            XInputDeviceSubType.GuitarAlternate,
            XInputDeviceSubType.DrumKit,
            XInputDeviceSubType.StageKit,
            XInputDeviceSubType.GuitarBass,
            XInputDeviceSubType.ProKeyboard,
            XInputDeviceSubType.DJTurntable,
            XInputDeviceSubType.ProGuitar,
        };

        // Dynamic ignore lists which are configurable via environment variable

        private readonly HashSet<uint> m_IgnoredHwids = new HashSet<uint>();

        private static uint HWID(ushort vendorId, ushort productId)
        {
            return (uint)((vendorId << 16) | productId);
        }

        public void Dispose()
        {
        }

        void ICustomInputService.Start()
        {
            // Steam will set this environment variable on games that it launches
            // to signify which devices are being handled by Steam Input
            LoadHwidList(m_IgnoredHwids, Environment.GetEnvironmentVariable("SDL_GAMECONTROLLER_IGNORE_DEVICES"));

            // SDL also supports SDL_GAMECONTROLLER_IGNORE_DEVICES_EXCEPT; it is omitted here for simplicity
        }

        void ICustomInputService.LateStart()
        {
        }

        void ICustomInputService.Stop()
        {
            m_IgnoredHwids.Clear();
        }

        void ICustomInputService.Update()
        {
        }

        private void LoadHwidList(HashSet<uint> list, string hint)
        {
            list.Clear();

            if (string.IsNullOrEmpty(hint))
            {
                return;
            }

            if (hint.StartsWith("@"))
            {
                hint = File.ReadAllText(hint.Substring(1));
            }

            // List is provided as a comma-separated string
            // 0x28de/0x1002,0x28de/0x1003,0x28de/0x1071,0x28de/0x1052,0x28de/0x1042,...

            void ParseHwid(int startIndex, int endIndex)
            {
                int separator = hint.IndexOf('/', startIndex, endIndex - startIndex);
                if (separator < 0)
                {
                    // something's not right here, skip
                    return;
                }

                string vidStr = hint.Substring(startIndex, separator - startIndex);
                string pidStr = hint.Substring(separator + 1, endIndex - (separator + 1));
                if (NumberUtils.TryParseHexU32(vidStr, out uint vid) && NumberUtils.TryParseHexU32(pidStr, out uint pid))
                {
                    list.Add(HWID((ushort)vid, (ushort)pid));
                }
            }

            char[] delimiters = { ',', '\n' };

            int index = 0;
            int nextIndex;
            while ((nextIndex = hint.IndexOfAny(delimiters, index)) >= 0)
            {
                try
                {
                    ParseHwid(index, nextIndex);
                }
                catch (Exception ex)
                {
                    Logging.Exception($"Failed to parse SDL hardware ID ({index} - {nextIndex})", ex);
                }

                index = nextIndex + 1;
            }

            // Handle final entry
            ParseHwid(index, hint.Length);
        }

        public bool IsDeviceAllowed(in LinuxDeviceInfo deviceInfo)
        {
            uint hwid = HWID(deviceInfo.vendorId, deviceInfo.productId);

            // Explicit allowances

            if (s_ForceAllowedHwids.Contains(hwid))
            {
                return true;
            }

            switch (deviceInfo.driver)
            {
                case Udev.DriverXpad:
                case Udev.DriverXpadNoOne:
                {
                    var subtype = (XInputDeviceSubType)deviceInfo.xusbSubtype;
                    if (s_ForceAllowedXusbSubtypes.Contains(subtype))
                    {
                        return true;
                    }
                    break;
                }
                case Udev.DriverXoneMadCatzStratocaster:
                case Udev.DriverXonePdpJaguar:
                case Udev.DriverXoneMadCatzDrumkit:
                {
                    return true;
                }
            }

            // Explicit bans

            if (s_BannedVendorIds.Contains(deviceInfo.vendorId) ||
                s_BannedHwids.Contains(hwid))
            {
                Logging.Verbose($"Ignoring device due to banned hardware IDs: {deviceInfo.vendorId:X4}:{deviceInfo.productId:X4}");
                return false;
            }

            if (deviceInfo.busType == input_bus_type.USB && s_BannedUsbHwids.Contains(hwid))
            {
                Logging.Verbose($"Ignoring device due to banned USB hardware IDs: {deviceInfo.vendorId:X4}:{deviceInfo.productId:X4}");
                return false;
            }

            // Name bans
            if (!string.IsNullOrEmpty(deviceInfo.product))
            {
                foreach (string beginning in s_DisallowedNameBeginnings)
                {
                    if (deviceInfo.product.StartsWith(beginning))
                    {
                        Logging.Verbose($"Ignoring device due to banned name prefix: {deviceInfo.product}");
                        return false;
                    }
                }

                foreach (string ending in s_DisallowedNameEndings)
                {
                    if (deviceInfo.product.EndsWith(ending))
                    {
                        Logging.Verbose($"Ignoring device due to banned name suffix: {deviceInfo.product}");
                        return false;
                    }
                }

                // HACK (copied from SDL): Ipega gamepads have modes with keyboard keys in addition to gamepad controls
                if (!deviceInfo.product.StartsWith("PG-"))
                {
                    foreach (string phrase in s_DisallowedNamePhrases)
                    {
                        if (deviceInfo.product.Contains(phrase))
                        {
                            Logging.Verbose($"Ignoring device due to banned name phrase: {deviceInfo.product}");
                            return false;
                        }
                    }
                }
            }

            // Steam virtual gamepads
            if (IsSteamVirtualGamepad(deviceInfo))
            {
                // SDL has an environment variable to manually enable/disable Steam's virtual gamepads
                string allowedHint = Environment.GetEnvironmentVariable("SDL_GAMECONTROLLER_ALLOW_STEAM_VIRTUAL_GAMEPAD");
                if (allowedHint == "0" || string.Equals(allowedHint, "false", StringComparison.OrdinalIgnoreCase))
                {
                    Logging.Verbose($"Ignoring Steam virtual gamepad due to SDL_GAMECONTROLLER_ALLOW_STEAM_VIRTUAL_GAMEPAD = 0");
                    return false;
                }

                if (LoadSteamVirtualGamepadInfo(
                    deviceInfo,
                    // Product is deliberately omitted, in case the provided name
                    // ends up matching a banned pattern
                    out _,
                    out ushort realVendorId,
                    out ushort realProductId,
                    out var steamDeviceType
                ))
                {
                    var copy = new LinuxDeviceInfo()
                    {
                        product = deviceInfo.product,
                        vendorId = realVendorId,
                        productId = realProductId,
                        steamDeviceType = steamDeviceType,
                        // Everything else intentionally left blank
                    };
                    if (IsDeviceAllowed(copy))
                    {
                        // This device needs to be handled by the input system
                        Logging.Verbose($"Ignoring Steam virtual gamepad for device that needs to be handled by us");
                        return false;
                    }
                }
            }

            // External ignores
            if (m_IgnoredHwids.Contains(hwid))
            {
                Logging.Verbose($"Ignoring device due to SDL_GAMECONTROLLER_IGNORE_DEVICES: {deviceInfo.vendorId:X4}:{deviceInfo.productId:X4}");
                return false;
            }

            return true;
        }

        public static bool IsSteamVirtualGamepad(in LinuxDeviceInfo deviceInfo)
        {
            return deviceInfo.vendorId == 0x28DE && deviceInfo.productId == 0x11FF;
        }

        public static bool LoadSteamVirtualGamepadInfo(
            in LinuxDeviceInfo deviceInfo,
            out string realDeviceName,
            out ushort realVendorId,
            out ushort realProductId,
            out SteamDeviceType steamDeviceType
        )
        {
            realDeviceName = "";
            realVendorId = 0;
            realProductId = 0;
            steamDeviceType = SteamDeviceType.Unknown;

            if (string.IsNullOrEmpty(deviceInfo.product))
            {
                return false;
            }

            // "Microsoft X-Box 360 pad 0"
            // SDL only looks for "pad " when getting the index
            const string slotNumPrefix = "pad ";
            int index = deviceInfo.product.IndexOf(slotNumPrefix);
            if (index < 0)
            {
                return false;
            }

            index += slotNumPrefix.Length;
            if (!NumberUtils.TryParseIntegerI32(deviceInfo.product.Substring(index), out int padNum))
            {
                return false;
            }

            // Steam stores info about the controller that backs each virtual gamepad in a file,
            // and passes the path to that file to games via an environment variable
            string infoPath = Environment.GetEnvironmentVariable("SteamVirtualGamepadInfo");
            if (string.IsNullOrEmpty(infoPath))
            {
                return true;
            }

            using (var file = File.OpenText(infoPath))
            {
                // Example file:
                // [slot 0]
                // name=Steam Controller
                // VID=0x28de
                // PID=0x1302
                // handle=0x0004fa9961904bba
                // type=steam

                string line;
                while ((line = file.ReadLine()) != null)
                {
                    const string slotStart = "[slot ";
                    const string slotEnd = "]";

                    int startIndex = line.IndexOf(slotStart);
                    int endIndex = line.IndexOf(slotEnd);
                    if (startIndex < 0 || endIndex < 0 || endIndex < startIndex)
                    {
                        continue;
                    }
                    startIndex += slotStart.Length;

                    string numText = line.Substring(startIndex, endIndex - startIndex);
                    if (!NumberUtils.TryParseHexI32(numText, out int configNum) || configNum != padNum)
                    {
                        continue;
                    }

                    while ((line = file.ReadLine()) != null)
                    {
                        if (line.Contains(slotStart))
                        {
                            break;
                        }

                        int delimiterIndex = line.IndexOf('=');
                        if (delimiterIndex < 0)
                        {
                            continue;
                        }

                        string key = line.Substring(0, delimiterIndex).Trim();
                        string value = line.Substring(delimiterIndex + 1).Trim();
                        switch (key)
                        {
                            case "name":
                            {
                                // Skip device names that are unlocalized, e.g. "#controller_xbox360"
                                if (!value.StartsWith("#"))
                                {
                                    realDeviceName = value;
                                }
                                break;
                            }
                            case "VID":
                            {
                                realVendorId = (ushort)NumberUtils.ParseHexU32(value);
                                break;
                            }
                            case "PID":
                            {
                                realProductId = (ushort)NumberUtils.ParseHexU32(value);
                                break;
                            }
                            case "type":
                            {
                                switch (value)
                                {
                                    case "unknown": steamDeviceType = SteamDeviceType.Unknown; break;
                                    case "standard": steamDeviceType = SteamDeviceType.Standard; break;
                                    case "xbox360": steamDeviceType = SteamDeviceType.Xbox360; break;
                                    case "xboxone": steamDeviceType = SteamDeviceType.XboxOne; break;
                                    case "ps3": steamDeviceType = SteamDeviceType.PS3; break;
                                    case "ps4": steamDeviceType = SteamDeviceType.PS4; break;
                                    case "ps5": steamDeviceType = SteamDeviceType.PS5; break;
                                    case "switchpro": steamDeviceType = SteamDeviceType.SwitchPro; break;
                                    case "joyconleft": steamDeviceType = SteamDeviceType.JoyconLeft; break;
                                    case "joyconright": steamDeviceType = SteamDeviceType.JoyconRight; break;
                                    case "joyconpair": steamDeviceType = SteamDeviceType.JoyconPair; break;
                                    case "gamecube": steamDeviceType = SteamDeviceType.Gamecube; break;
                                    case "steam": steamDeviceType = SteamDeviceType.Steam; break;
                                }
                                break;
                            }
                        }
                    }

                    return true;
                }
            }

            Logging.Verbose($"Could not get Steam virtual gamepad info for {deviceInfo.product}");
            return false;
        }
    }
}
#endif
