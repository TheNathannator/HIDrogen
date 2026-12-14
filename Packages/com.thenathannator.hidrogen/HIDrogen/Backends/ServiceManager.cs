using System;
using System.Collections.Generic;

namespace HIDrogen.Backend
{
    internal static class ServiceManager
    {
        private static readonly List<ICustomInputService> s_Services = new List<ICustomInputService>();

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
            foreach (var service in s_Services)
            {
                service.Stop();
                service.Dispose();
            }
            s_Services.Clear();
        }

        public static void Update()
        {
            foreach (var service in s_Services)
            {
                service.Update();
            }
        }
    }
}