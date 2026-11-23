using System;
using System.Collections.Generic;

namespace NetProto.Core
{
    /// <summary>
    /// Minimal DI container. Composition happens in NetProto.App (AppInstaller);
    /// consumers resolve via <see cref="Services"/>.
    /// </summary>
    public sealed class ServiceRegistry
    {
        readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        public ServiceRegistry Register<T>(T instance) where T : class
        {
            _services[typeof(T)] = instance ?? throw new ArgumentNullException(nameof(instance));
            return this;
        }

        public T Get<T>() where T : class
        {
            if (_services.TryGetValue(typeof(T), out var s)) return (T)s;
            throw new InvalidOperationException($"Service {typeof(T).Name} is not registered");
        }

        public bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out var s))
            {
                service = (T)s;
                return true;
            }
            service = null;
            return false;
        }
    }

    public static class Services
    {
        public static readonly ServiceRegistry Registry = new ServiceRegistry();
        public static T Get<T>() where T : class => Registry.Get<T>();
        public static bool TryGet<T>(out T service) where T : class => Registry.TryGet(out service);
    }
}
