using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen.Backend.USB
{
    // only required for integration with BackendDeviceManager;
    // all other logic is handled in Xbox360ReceiverPort
    internal class Xbox360ReceiverBackendDevice : IBackendDevice
    {
        private readonly Xbox360ReceiverPort m_Port;

        public Xbox360ReceiverBackendDevice(Xbox360ReceiverPort port)
        {
            m_Port = port;
        }

        public void Dispose()
        {
        }

        public void OnAdded(int backendDeviceId)
        {
        }

        public void OnRemoved()
        {
        }

        public unsafe long ExecuteCommand(InputDeviceCommand* command)
        {
            // System commands
            // if (command->type == EnableDeviceCommand.Type)
            //     return Enable(command);
            // if (command->type == DisableDeviceCommand.Type)
            //     return Disable(command);
            // if (command->type == QueryEnabledStateCommand.Type)
            //     return IsEnabled(command);
            // if (command->type == RequestSyncCommand.Type)
            //     return SyncState(command);
            // if (command->type == RequestResetCommand.Type)
            //     return ResetState(command);
            // if (command->type == QueryCanRunInBackground.Type)
            //     return CanRunInBackground(command);

            if (command->type == DualMotorRumbleCommand.Type)
                return m_Port.SetRumble((DualMotorRumbleCommand*)command);

            return -1;
        }
    }
}
