# HIDrogen

An add-on for the [Unity InputSystem](https://github.com/Unity-Technologies/InputSystem) package that provides additional input backends, including proper HID support on Linux, and raw Xbox One controller support via GameInput on Windows.

<small>(pronounced "hih-droh-gin"; "hydrogen" but with a soft "i" instead of a "y")</small>

## Table of Contents

- [Usage](#usage)
- [Configuration](#configuration)
- [Available Backends](#available-backends)
  - [Replacement `evdev` Joystick Support on Linux](#replacement-evdev-joystick-support-on-linux)
  - [Raw HID Support on Linux](#raw-hid-support-on-linux)
  - [Xbox One Controllers on Windows via GameInput](#xbox-one-controllers-on-windows-via-gameinput)
  - [XInput Backend on Windows for Unity 2022.2+](#xinput-backend-on-windows-for-unity-20222)
  - [Raw USB Support](#raw-usb-support)
- [License](#license)

## Usage

After installation, this package integrates and operates on its own. No manual initialization or interaction is required.

## Configuration

Some configuration is available through compile-defines. These defines apply to all backends:

- `HIDROGEN_VERBOSE_LOGGING`: Enables verbose logging to help debug issues with devices.

## Available Backends

### Replacement `evdev` Joystick Support on Linux

Unity's native joystick support on Linux is rampantly buggy and incorrectly maps several controls on many devices. Moreover, even if its mappings functioned correctly, the device descriptions it reports are barren and don't provide any reliable information with which to match device layouts against (not even the device strings are consistently usable, as Unity 2019.4 reports completely bogus ones due to an incorrect lookup implementation).

This replacement backend completely shims out the native joystick support and replaces it with a custom implementation that interfaces with `evdev` directly. The generic mappings for this backend have been ensured to be correct for all well-designed input devices, and it is additionally possible to create custom device layouts on top of these mappings.

#### Dependencies

This backend relies on `libudev` for device introspection and hotplug monitoring. By installing this package, your project will become dependent on it as well. On distributions that use `apt`, the following command should do the trick (if it isn't already installed on the system):

```
sudo apt install libudev1
```

### Raw HID Support on Linux

This backend provides raw HID support on Linux through the `hidraw` kernel driver. Raw input/output reports and device descriptor retrieval are implemented, which allows the built-in HID functionality of the input system to work as expected, including custom device layouts.

#### Dependencies

This backend relies on `libudev` for device introspection and hotplug monitoring. By installing this package, your project will become dependent on it as well. On distributions that use `apt`, the following command should do the trick (if it isn't already installed on the system):

```
sudo apt install libudev1
```

You will also need to create a udev rules file to allow access to the hidraw devices you wish to handle:

```
# Match against vendor and product ID
KERNEL=="hidraw*", ATTRS{idVendor}=="04d8", ATTRS{idProduct}=="003f", TAG+="uaccess"
# Other attributes are available, but VID/PID are the easiest to work with.

# Note that filtering by usage/usage page through ATTRS alone is not possible, as hidraw operates on a device level
# and not a collection level. You *must* match every set of hardware IDs you wish to handle.

# For investigative purposes, it is also possible to omit the attributes and allow all hidraw devices to be accessed.
# !This is *not* recommended for production, as it unnecessarily opens up every HID device to raw access!
```

This rules file will need to be installed on the end-user's system alongside your application. It should be placed in `/etc/udev/rules.d`, and it must come before `73-seat-late.rules` lexicographically for `TAG+="uaccess"` to work.

### Xbox One Controllers on Windows via GameInput

This backend provides raw Xbox One controller support through the [GameInput API](https://learn.microsoft.com/en-us/gaming/gdk/_content/gc/input/overviews/input-overview) on Windows. Raw inputs and outputs are supported, allowing similar custom device layout support as with HID devices.

#### Dependencies

This backend depends on GameInput being installed on the user's system. Although it is installed by default on recent versions of Windows, there is a redistributable that is recommended to be used in an installer bundle to provide compatibility with older versions. Refer to the [GameInput documentation](https://learn.microsoft.com/en-us/gaming/gdk/_content/gc/input/overviews/input-nuget) for full details.

#### Notes

- As of the time of writing, the GameInput function that is responsible for sending raw output reports is not currently implemented. All output commands will silently fail until it gets implemented. (Only the `E_NOTIMPL` HRESULT is treated as success, all others will be logged and generate a proper failure code.)
- Gamepads reported through GameInput are ignored, to ensure no duplicate devices will occur between GameInput and XInput.

### XInput Backend on Windows for Unity 2022.2+

This backend reintroduces XInput support to Unity 2022.2 and onward; starting from 2022.2 they switched to Windows.Gaming.Input for gamepad support. All existing XInput layouts and commands are supported through this backend, except for gamepads, which will be handled by the native backend already and are ignored.

#### Notes

- This backend will only enable itself in Unity 2022.2 and onward. No special setup is needed for it.
- This backend does not respect the `InputSystem.pollingFrequency` setting currently, it uses a hard-set sleep time of 1 ms.

### Raw USB Support

This backend supports specific kinds of devices via raw USB.

#### Dependencies

This backend depends on `libusb-1.0`.

- On Windows and Mac, this is provided with the package.
- On Linux, it will need to be installed manually. On distributions that use `apt`, the following command should do the trick:

  ```
  sudo apt install libusb-1.0-0
  ```

  - Additionally, for Xbox 360 receiver support, the [Resources/69-hidrogen-x360-receiver.rules](Resources/69-hidrogen-x360-receiver.rules) rules file must be installed in `/etc/udev/rules.d`.

## License

This package is licensed under the MIT license. See [LICENSE.md](LICENSE.md) for details.

### Third-Party Components

This package contains or dynamically links with some third-party components which may be licensed under different terms:

| Component | Usage | License |
| :-------- | :---- | :------ |
| [libudev](https://github.com/systemd/systemd/tree/main/src/libudev) | Dynamic library (system-provided) | [LGPL-2.1-or-later](https://github.com/systemd/systemd/blob/main/LICENSES/README.md)
| [libusb](https://github.com/libusb/libusb) | Dynamic library (package-provided for Windows/Mac, system-provided for Linux) | [LGPL-2.0-or-later](https://github.com/libusb/libusb/blob/master/COPYING)
| [SharpGameInput](https://github.com/TheNathannator/SharpGameInput) | Pre-compiled assembly (package-provided) | [MIT](https://github.com/TheNathannator/SharpGameInput/blob/main/LICENSE.md)
