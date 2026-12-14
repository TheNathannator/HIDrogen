using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace HIDrogen.Backend
{
    internal interface ICustomInputBackend : IDisposable
    {
        void Start();
        void Stop();

        void Update();
    }

    internal static class BackendManager
    {
        private static readonly List<ICustomInputBackend> s_Backends = new List<ICustomInputBackend>();
        private static readonly List<ICustomInputService> s_Services = new List<ICustomInputService>();

        public static bool TryCreateBackend<T>()
            where T : ICustomInputBackend, new()
        {
            foreach (var existing in s_Backends)
            {
                if (existing is T)
                {
                    Logging.Error($"{typeof(T).Name} already exists!");
                    return false;
                }
            }

            try
            {
                var backend = new T();
                s_Backends.Add(backend);
                return true;
            }
            catch (Exception ex)
            {
                Logging.Exception($"Failed to create {typeof(T).Name}", ex);
                return false;
            }
        }

        public static bool TryCreateService<T>()
            where T : ICustomInputService, new()
        {
            foreach (var existing in s_Services)
            {
                if (existing is T)
                {
                    Logging.Error($"{typeof(T).Name} already exists!");
                    return false;
                }
            }

            try
            {
                var service = new T();
                s_Services.Add(service);
                return true;
            }
            catch (Exception ex)
            {
                Logging.Exception($"Failed to create {typeof(T).Name}", ex);
                return false;
            }
        }

        public static T TryGetBackend<T>()
            where T : ICustomInputBackend
        {
            foreach (var backend in s_Backends)
            {
                if (backend is T target)
                {
                    return target;
                }
            }

            return default;
        }

        public static T TryGetService<T>()
            where T : ICustomInputService
        {
            foreach (var service in s_Services)
            {
                if (service is T target)
                {
                    return target;
                }
            }

            return default;
        }

        public static void Start()
        {
            for (int i = 0; i < s_Backends.Count; i++)
            {
                var backend = s_Backends[i];
                try
                {
                    backend.Start();
                }
                catch (Exception ex)
                {
                    backend.Dispose();
                    s_Backends.RemoveAt(i--);
                    Logging.Exception($"Failed to start {backend.GetType().Name}!", ex);
                }
            }

            for (int i = 0; i < s_Services.Count; i++)
            {
                var service = s_Services[i];
                try
                {
                    service.Start();
                }
                catch (Exception ex)
                {
                    service.Dispose();
                    s_Services.RemoveAt(i--);
                    Logging.Exception($"Failed to start {service.GetType().Name}!", ex);
                }
            }

            for (int i = 0; i < s_Services.Count; i++)
            {
                var service = s_Services[i];
                try
                {
                    service.LateStart();
                }
                catch (Exception ex)
                {
                    service.Dispose();
                    s_Services.RemoveAt(i--);
                    Logging.Exception($"Failed to late-start {service.GetType().Name}!", ex);
                }
            }
        }

        public static void Stop()
        {
            foreach (var backend in s_Backends)
            {
                backend.Stop();
                backend.Dispose();
            }
            s_Backends.Clear();

            foreach (var service in s_Services)
            {
                service.Stop();
                service.Dispose();
            }
            s_Services.Clear();
        }

        public static void Update()
        {
            // Update services first so that they may interact with backends in the correct order
            foreach (var service in s_Services)
            {
                service.Update();
            }

            foreach (var backend in s_Backends)
            {
                backend.Update();
            }
        }
    }
}