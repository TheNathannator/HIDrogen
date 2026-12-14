#if UNITY_STANDALONE_LINUX
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports;
using HIDrogen.Imports.Linux;
using HIDrogen.Imports.Posix;
using HIDrogen.LowLevel;
using HIDrogen.Utilities;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.InputSystem.Layouts;

// TODO:
// - Try to correlate sibling evdev devices together;
//   e.g. pair the accelerometer of a PS controller to its main gamepad inputs

namespace HIDrogen.Backend.Linux
{
    using static Evdev;

    internal partial class EvdevBackend : ICustomInputService, IUdevProbe
    {
        private readonly Dictionary<string, int> m_BackendIdsBySyspath = new Dictionary<string, int>();

        public void Dispose()
        {
        }

        public void Start()
        {
        }

        public void LateStart()
        {
        }

        public void Stop()
        {
            m_BackendIdsBySyspath.Clear();
        }

        public void Update()
        {
        }

        public bool ProbeDeviceAdd(udev_context udev, udev_device device)
        {
            if (device.get_subsystem().ToString() != Udev.SubsystemInput)
            {
                return false;
            }

            string syspath = device.get_syspath().ToString();
            string evdevPath = device.get_devnode().ToString();
            if (syspath == null || evdevPath == null)
            {
                return false;
            }

            if (m_BackendIdsBySyspath.ContainsKey(syspath))
            {
                // Return true so that this device is not considered by other backends
                return true;
            }

            // We only want evdev devices here, not joydev or any other kinds of input devices
            string sysname = device.get_sysname().ToString();
            if (sysname == null || !sysname.StartsWith("event"))
            {
                return false;
            }

            // udev determines device classes for us via device proprties.
            // It handles various edge cases which would be very inconvenient to reimplement ourselves.
            // If this property is not set, assume the device is irrelevant and discard it.
            // Note that this property has false positives, so we perform additional filtering later.
            string hasJoystick = device.get_property_value("ID_INPUT_JOYSTICK").ToString();
            if (!NumberUtils.TryParseIntegerU32(hasJoystick, out uint value) || value == 0)
            {
                return false;
            }

            var evdevFd = Fcntl.open(evdevPath, Fcntl.O_RDONLY | Fcntl.O_CLOEXEC);
            try
            {
                if (evdevFd == null || evdevFd.IsInvalid)
                {
                    // Ignore permission errors in logs
                    if (!Posix.errno.IsFilePermission() && !Posix.errno.IsDeviceDisconnect())
                    {
                        Logging.LastError("Failed to open evdev device");
                    }
                    return false;
                }

                var filter = ServiceManager.TryGetService<LinuxDeviceFilter>();

                if (!CollectDeviceInfo(udev, device, evdevFd, out var deviceInfo) ||
                    (filter != null && !filter.IsDeviceAllowed(device, deviceInfo)) ||
                    !CreateEvdevCapabilities(udev, device, evdevFd, deviceInfo, out var capabilities))
                {
                    return false;
                }

                Logging.Verbose($"Adding evdev device {evdevPath}");

                var description = new InputDeviceDescription()
                {
                    interfaceName = EvdevDefinitions.InterfaceName,
                    manufacturer = deviceInfo.manufacturer,
                    product = deviceInfo.product,
                    serial = deviceInfo.serial,
                    version = deviceInfo.revision.ToString(CultureInfo.InvariantCulture),
                    capabilities = JsonUtility.ToJson(capabilities),
                };
                var backendDevice = new EvdevBackendDevice(evdevFd, capabilities);

                if (!BackendDeviceManager.TryAddDeviceNow(backendDevice, description, out int backendDeviceId))
                {
                    Logging.Verbose($"Failed to add evdev device {evdevPath}");
                    return false;
                }

                m_BackendIdsBySyspath.Add(syspath, backendDeviceId);
                return true;
            }
            catch
            {
                evdevFd.Dispose();
                throw;
            }
        }

        public void ProbeDeviceRemove(udev_context udev, udev_device device)
        {
            if (device.get_subsystem().ToString() != Udev.SubsystemInput)
            {
                return;
            }

            string syspath = device.get_syspath().ToString();
            if (syspath != null && m_BackendIdsBySyspath.TryGetValue(syspath, out int backendDeviceId))
            {
                Logging.Verbose($"Removing evdev device {device.get_devnode().ToString()}");

                BackendDeviceManager.RemoveDeviceNow(backendDeviceId);
                m_BackendIdsBySyspath.Remove(syspath);
            }
        }

        private static bool CollectDeviceInfo(
            udev_context udev,
            udev_device evdev,
            fd evdevFd,
            out LinuxDeviceInfo deviceInfo
        )
        {
            deviceInfo = new LinuxDeviceInfo();

            var inputIds = new input_id();
            if (Ioctl.ioctl(evdevFd, EVIOCGID, ref inputIds) < 0)
            {
                Logging.LastError("Failed to get input IDs");
                return false;
            }

            // Retrieve info from evdev first
            deviceInfo.busType = inputIds.bustype;
            deviceInfo.vendorId = inputIds.vendor;
            deviceInfo.productId = inputIds.product;
            deviceInfo.revision = inputIds.version;

            deviceInfo.product = GetDeviceString(evdevFd, EVIOCGNAME(0));
            deviceInfo.serial = GetDeviceString(evdevFd, EVIOCGUNIQ(0));

            // Then query udev for any fixups or missing properties

            // The kernel doesn't report the revision correctly for all device types for whatever reason
            // USB HID devices for example have bcdHID reported instead of bcdDevice
            // udev seems to smooth this over, so trust its judgement over evdev's
            var id_revision = evdev.get_property_value("ID_REVISION");
            if (!id_revision.IsInvalid && NumberUtils.TryParseHexU16(id_revision.ToString(), out ushort realRevision))
            {
                deviceInfo.revision = realRevision;
            }

            // Retrieve device driver from parents
            for (var parent = evdev.get_parent(); parent != null && !parent.IsInvalid; parent = parent.get_parent())
            {
                if (parent.get_subsystem().ToString() != Udev.SubsystemInput)
                {
                    deviceInfo.driver = parent.get_driver().ToString();
                    if (!string.IsNullOrEmpty(deviceInfo.driver))
                    {
                        break;
                    }
                }
            }

            // xpad-noone is just a variant of the xpad driver, so normalize it to "xpad"
            if (deviceInfo.driver == Udev.DriverXpadNoOne)
            {
                deviceInfo.driver = Udev.DriverXpad;
            }

            switch (deviceInfo.busType)
            {
                case input_bus_type.USB:
                {
                    FixupUsbInfo(udev, evdev, evdevFd, ref deviceInfo);
                    break;
                }
                case input_bus_type.BLUETOOTH:
                {
                    FixupBluetoothInfo(udev, evdev, evdevFd, ref deviceInfo);
                    break;
                }
            }

            if (LinuxSteamManager.IsVirtualController(deviceInfo.vendorId, deviceInfo.productId))
            {
                FixupSteamVirtualGamepadInfo(udev, evdev, evdevFd, ref deviceInfo);
            }

            return true;
        }

        private static unsafe string GetDeviceString(fd fd, IoCode ioCode)
        {
            const int maxLength = 256;

            var str = UTF8String.WithByteLength(maxLength);
            try
            {
                ioCode.size = maxLength;
                if (Ioctl.ioctl_unsafe(fd, ioCode, (void*)str.ToPtr()) < 0)
                {
                    if (Posix.errno != Errno.ENOENT)
                    {
                        Logging.LastError("Could not get evdev device string");
                    }
                    return null;
                }

                return str.ToString();
            }
            finally
            {
                str.Dispose();
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct XUSBVendorDescriptorHeader
        {
            public usb_descriptor_header header;
            public ushort bcdXUSB;
            public byte bDeviceSubtype;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal unsafe struct Santroller2VendorDescriptor
        {
            public usb_descriptor_header header;
            public fixed byte signature[4]; // "SANT"
            public byte bVersion; // 2
            public byte bSubtype;
            public byte bCapabilities;

            public bool IsValid =>
                signature[0] == 'S' &&
                signature[1] == 'A' &&
                signature[2] == 'N' &&
                signature[3] == 'T' &&
                bVersion == 2;
        }

        private static unsafe void FixupUsbInfo(
            udev_context udev,
            udev_device evdev,
            fd evdevFd,
            ref LinuxDeviceInfo deviceInfo
        )
        {
            using (var usb_device = evdev.get_parent_with_subsystem_devtype(Udev.SubsystemUsb, Udev.DevtypeUsbDevice))
            using (var usb_interface = evdev.get_parent_with_subsystem_devtype(Udev.SubsystemUsb, Udev.DevtypeUsbInterface))
            {
                if (usb_device == null || usb_device.IsInvalid ||
                    usb_interface == null || usb_interface.IsInvalid)
                {
                    return;
                }

                deviceInfo.manufacturer = usb_device.get_sysattr_value("manufacturer").ToString();
                deviceInfo.product = usb_device.get_sysattr_value("product").ToString();

                // Drivers such as xpad leave the evdev uniq string empty
                if (string.IsNullOrWhiteSpace(deviceInfo.serial))
                {
                    var serial_attr = usb_device.get_sysattr_value("serial");
                    if (!serial_attr.IsInvalid)
                    {
                        deviceInfo.serial = serial_attr.ToString();
                    }
                }

                // Device-specific fixups

                // XUSB via xpad
                if (deviceInfo.driver == Udev.DriverXpad)
                {
                    using (var xusbDescriptorBuffer = ReadUsbDescriptor(usb_device, usb_interface, 0x21))
                    {
                        if (xusbDescriptorBuffer.length >= sizeof(XUSBVendorDescriptorHeader))
                        {
                            var sanscriptor = (XUSBVendorDescriptorHeader*)xusbDescriptorBuffer.bufferPtr;
                            deviceInfo.xusbSubtype = sanscriptor->bDeviceSubtype;
                        }
                    }
                }

                // Santroller 2
                if (deviceInfo.vendorId == 0x1209 && deviceInfo.productId == 0x2883)
                {
                    // Santroller 2 stores a user-configurable profile name here
                    var interface_attr = usb_interface.get_sysattr_value("interface");
                    if (!interface_attr.IsInvalid)
                    {
                        deviceInfo.product = interface_attr.ToString();
                    }

                    // XInput mode does not include the Santroller descriptor
                    if (deviceInfo.driver != Udev.DriverXpad)
                    {
                        using (var sanscriptorBuffer = ReadUsbDescriptor(usb_device, usb_interface, 0xFF))
                        {
                            if (sanscriptorBuffer.length >= sizeof(Santroller2VendorDescriptor))
                            {
                                var sanscriptor = (Santroller2VendorDescriptor*)sanscriptorBuffer.bufferPtr;
                                if (sanscriptor->IsValid)
                                {
                                    deviceInfo.santrollerSubtype = sanscriptor->bSubtype;
                                    deviceInfo.santrollerCapabilities = sanscriptor->bCapabilities;
                                }
                            }
                        }
                    }
                }
            }
        }

        private static bool GetUsbInterfaceNumber(
            udev_device usb_interface,
            out uint bInterfaceNumber,
            out uint bAlternateSetting
        )
        {
            bInterfaceNumber = 0;
            bAlternateSetting = 0;

            var bInterfaceNumber_attr = usb_interface.get_sysattr_value("bInterfaceNumber").ToString();
            var bAlternateSetting_attr = usb_interface.get_sysattr_value("bAlternateSetting").ToString();

            // bInterfaceNumber is formatted as hex, bAlternateSetting as space-padded decimal
            return NumberUtils.TryParseHexU32(bInterfaceNumber_attr, out bInterfaceNumber) &&
                NumberUtils.TryParseIntegerU32(bAlternateSetting_attr, out bAlternateSetting);
        }

        private static unsafe TempNativeBuffer<byte> ReadUsbDescriptor(
            udev_device usb_device,
            udev_device usb_interface,
            byte bDescriptorType
        )
        {
            string syspath = usb_device.get_syspath().ToString();
            if (syspath == null)
            {
                return default;
            }

            if (!GetUsbInterfaceNumber(usb_interface, out uint bInterfaceNumber, out uint bAlternateSetting))
            {
                return default;
            }

            using (var fddesc = Fcntl.open(Path.Combine(syspath, "descriptors"), Fcntl.O_RDONLY | Fcntl.O_CLOEXEC))
            {
                if (fddesc == null || fddesc.IsInvalid)
                {
                    Logging.LastError("Failed to open USB descriptors file");
                    return default;
                }

                // bLength is a single byte, so no descriptor can be larger than this
                byte* buffer = stackalloc byte[byte.MaxValue];
                var header = (usb_descriptor_header*)buffer;

                bool foundInterface = false;
                while (Fcntl.read(fddesc, buffer, sizeof(usb_descriptor_header)) == sizeof(usb_descriptor_header))
                {
                    if (header->bLength < sizeof(usb_descriptor_header))
                    {
                        // Malformed descriptor
                        return default;
                    }

                    int bodyLength = header->bLength - sizeof(usb_descriptor_header);
                    if (bodyLength > 0)
                    {
                        int bytesRead = Fcntl.read(fddesc, buffer + sizeof(usb_descriptor_header), bodyLength);
                        if (bytesRead != bodyLength)
                        {
                            // Bad read
                            Logging.LastError("Failed to read USB descriptor body");
                            return default;
                        }
                    }

                    if (header->bDescriptorType == (byte)libusb_descriptor_type.INTERFACE)
                    {
                        if (header->bLength < sizeof(usb_interface_descriptor))
                        {
                            // Malformed descriptor
                            return default;
                        }

                        var iface = (usb_interface_descriptor*)buffer;
                        foundInterface =
                            iface->bInterfaceNumber == bInterfaceNumber &&
                            iface->bAlternateSetting == bAlternateSetting;
                    }
                    else if (foundInterface && header->bDescriptorType == bDescriptorType)
                    {
                        var ownedBuffer = new TempNativeBuffer<byte>(header->bLength);
                        UnsafeUtility.MemCpy(ownedBuffer.bufferPtr, buffer, header->bLength);
                        return ownedBuffer;
                    }
                }
            }

            return default;
        }

        private static void FixupBluetoothInfo(
            udev_context udev,
            udev_device evdev,
            fd evdevFd,
            ref LinuxDeviceInfo deviceInfo
        )
        {
            // No general fixups to perform, so we go straight to device-specific ones

            // Santroller 2
            if (deviceInfo.vendorId == 0x1209 && deviceInfo.productId == 0x2883)
            {
                deviceInfo.santrollerSubtype = (byte)(deviceInfo.revision >> 8);
            }
        }

        private static void FixupSteamVirtualGamepadInfo(
            udev_context udev,
            udev_device evdev,
            fd evdevFd,
            ref LinuxDeviceInfo deviceInfo
        )
        {
            var steamManager = ServiceManager.TryGetService<LinuxSteamManager>();
            if (steamManager != null && steamManager.GetVirtualDeviceInfo(evdev, out var steamInfo))
            {
                deviceInfo.product = steamInfo.name;
                deviceInfo.steamDeviceType = steamInfo.type;
            }
        }

        private static unsafe bool CreateEvdevCapabilities(
            udev_context udev,
            udev_device evdev,
            fd fd,
            in LinuxDeviceInfo deviceInfo,
            out EvdevCapabilities capabilities
        )
        {
            capabilities = new EvdevCapabilities()
            {
                driver = deviceInfo.driver,

                busType = deviceInfo.busType,
                vendorId = deviceInfo.vendorId,
                productId = deviceInfo.productId,

                xusbSubtype = deviceInfo.xusbSubtype,

                santrollerSubtype = deviceInfo.santrollerSubtype,
                santrollerCapabilities = deviceInfo.santrollerCapabilities,

                steamDeviceType = deviceInfo.steamDeviceType,

                supportedKeys = Array.Empty<input_key_code>(),
                supportedAbs = Array.Empty<EvdevSupportedAbs>(),
                supportedRel = Array.Empty<input_rel_code>(),
            };

            // note: C# 7.3 does not allow directly placing a `stackalloc` expression as an argument
            var keyMaskPtr = stackalloc UIntPtr[KEY_MAX_LONGS];
            var absMaskPtr = stackalloc UIntPtr[ABS_MAX_LONGS];
            var relMaskPtr = stackalloc UIntPtr[REL_MAX_LONGS];

            var keyMask = new EvdevBits<input_key_code>(keyMaskPtr, KEY_MAX_LONGS);
            var absMask = new EvdevBits<input_abs_code>(absMaskPtr, ABS_MAX_LONGS);
            var relMask = new EvdevBits<input_rel_code>(relMaskPtr, REL_MAX_LONGS);

            if (keyMask.Populate(fd, EVIOCGBIT(input_event_type.EV_KEY, keyMask.count)) < 0 ||
                absMask.Populate(fd, EVIOCGBIT(input_event_type.EV_ABS, absMask.count)) < 0 ||
                relMask.Populate(fd, EVIOCGBIT(input_event_type.EV_REL, relMask.count)) < 0)
            {
                Logging.LastError("Failed to get evdev masks");
                return false;
            }

            // Collect into lists for easier use
            var supportedKeys = new List<input_key_code>();
            var supportedAbs = new List<EvdevSupportedAbs>();
            var supportedRel = new List<input_rel_code>();

            for (input_key_code key = 0; key < input_key_code.KEY_MAX; key++)
            {
                if (keyMask.TestBit(key))
                {
                    supportedKeys.Add(key);
                }
            }

            for (input_abs_code abs = 0; abs < input_abs_code.ABS_MAX; abs++)
            {
                if (absMask.TestBit(abs))
                {
                    var absInfo = new input_absinfo();
                    if (Ioctl.ioctl(fd, EVIOCGABS(abs), ref absInfo) < 0)
                    {
                        Logging.LastError($"Failed to get evdev absinfo, skipping {abs}");
                        continue;
                    }

                    absInfo.value = 0; // we don't care about the retrieved state here

                    supportedAbs.Add(new EvdevSupportedAbs()
                    {
                        code = abs,
                        info = absInfo,
                    });
                }
            }

            for (input_rel_code rel = 0; rel < input_rel_code.REL_MAX; rel++)
            {
                if (relMask.TestBit(rel))
                {
                    supportedRel.Add(rel);
                }
            }

            capabilities.supportedKeys = supportedKeys.ToArray();
            capabilities.supportedAbs = supportedAbs.ToArray();
            capabilities.supportedRel = supportedRel.ToArray();

            return true;
        }
    }
}
#endif
