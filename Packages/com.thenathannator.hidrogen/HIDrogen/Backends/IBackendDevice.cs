using System;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen.Backend
{
    internal interface IBackendDevice : IDisposable
    {
        void OnAdded(int backendDeviceId);
        void OnRemoved();

        unsafe long ExecuteCommand(InputDeviceCommand* command);
    }
}
