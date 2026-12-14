using System;

namespace HIDrogen.Backend
{
    internal interface ICustomInputService : IDisposable
    {
        void Start();
        void LateStart();
        void Stop();

        void Update();
    }
}
