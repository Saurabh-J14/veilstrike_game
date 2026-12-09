using System;
using System.Collections.Generic;

namespace Veilstrike.Core
{
    /// <summary>
    /// Tiny service locator. Gameplay code asks for interfaces (ISaveService, IAuthService,
    /// IMultiplayerService) so the offline implementations can later be swapped for
    /// online ones (Unity Gaming Services) without touching gameplay code.
    /// </summary>
    public static class Services
    {
        static readonly Dictionary<Type, object> map = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class => map[typeof(T)] = service;

        public static T Get<T>() where T : class
        {
            if (map.TryGetValue(typeof(T), out var s)) return (T)s;
            throw new InvalidOperationException(
                $"Service {typeof(T).Name} is not registered. Make sure the Boot scene (GameBootstrap) loads first.");
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            if (map.TryGetValue(typeof(T), out var s)) { service = (T)s; return true; }
            service = null;
            return false;
        }

        public static void Clear() => map.Clear();
    }
}
