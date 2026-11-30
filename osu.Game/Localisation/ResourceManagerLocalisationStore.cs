// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Threading;
using System.Threading.Tasks;
using g0v0.Game.Resources;
using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public class ResourceManagerLocalisationStore : ILocalisationStore
    {
        private readonly Dictionary<string, string?> lookupCache = new Dictionary<string, string?>();
        private readonly Dictionary<string, ResourceManager?> resourceManagers = new Dictionary<string, ResourceManager?>();

        public ResourceManagerLocalisationStore(string cultureCode)
        {
            EffectiveCulture = new CultureInfo(cultureCode);
        }

        public void Dispose()
        {
        }

        public string? Get(string lookup)
        {
            lock (lookupCache)
            {
                if (lookupCache.TryGetValue(lookup, out string? cached))
                    return cached;
            }

            string? result = getInternal(lookup);

            lock (lookupCache)
            {
                // It's important to cache both lookup successes and failures here.
                // The strings cannot really change under the game, so there's no risk of having a lookup fail now but succeed at some point later,
                // and lookup failures are *more* costly than successes as they incur a scan of *all* strings in resources.
                lookupCache[lookup] = result;
            }

            return result;
        }

        private string? getInternal(string lookup)
        {
            string[] split = lookup.Split(':');

            if (split.Length < 2)
                return null;

            string ns = split[0];
            string key = split[1];

            // When using the English culture, prefer the fallbacks rather than resource-baked strings.
            // They are guaranteed to be up-to-date, and is also what a developer expects to see when making changes to `xxxStrings.cs` files.
            if (EffectiveCulture.Name == @"en")
                return null;

            lock (resourceManagers)
            {
                // g0v0.Game.Resources carries translations for all game namespaces (including upstream osu.Game.Resources.* prefixes),
                // so it is consulted first. Only cultures it actually has are used from it; its neutral (English) strings are not, so that
                // a namespace it does not translate into this culture still falls back to the assembly the namespace names.
                var resourcesManager = getManager(G0v0Resources.ResourceAssembly, ns);

                if (resourcesManager != null)
                {
                    string? translated = getTranslated(resourcesManager, key);
                    if (translated != null)
                        return translated;
                }

                var manager = getManager(findAssembly(ns), ns);

                if (manager == null || manager == resourcesManager)
                    return null;

                try
                {
                    return manager.GetString(key, EffectiveCulture);
                }
                catch (MissingManifestResourceException)
                {
                    // in the case the manifest is missing, it is likely that the user is adding code-first implementations of new localisation namespaces.
                    // it's fine to ignore this as localisation will fallback to default values.
                    return null;
                }
            }
        }

        /// <summary>
        /// Looks up <paramref name="key"/> in <paramref name="manager"/> for <see cref="EffectiveCulture"/> and its parents, excluding the neutral culture.
        /// </summary>
        private string? getTranslated(ResourceManager manager, string key)
        {
            for (var culture = EffectiveCulture; !string.IsNullOrEmpty(culture.Name); culture = culture.Parent)
            {
                try
                {
                    string? value = manager.GetResourceSet(culture, true, false)?.GetString(key);
                    if (value != null)
                        return value;
                }
                catch (MissingManifestResourceException)
                {
                    return null;
                }
            }

            return null;
        }

        /// <summary>
        /// Returns a (cached) <see cref="ResourceManager"/> for <paramref name="ns"/> in <paramref name="assembly"/>, or <c>null</c> if the assembly does not embed that namespace.
        /// </summary>
        private ResourceManager? getManager(Assembly? assembly, string ns)
        {
            if (assembly == null)
                return null;

            string cacheKey = assembly.GetName().Name + @"|" + ns;

            if (!resourceManagers.TryGetValue(cacheKey, out var manager))
            {
                // Satellite-only namespaces cannot exist: every built namespace has a neutral resource in the main assembly.
                bool embedded = assembly.GetManifestResourceInfo(ns + @".resources") != null;
                resourceManagers[cacheKey] = manager = embedded ? new ResourceManager(ns, assembly) : null;
            }

            return manager;
        }

        /// <summary>
        /// Traverses backwards through periods in the namespace to find a matching loaded assembly.
        /// </summary>
        private static Assembly? findAssembly(string ns)
        {
            var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();
            string assemblyName = ns;

            while (!string.IsNullOrEmpty(assemblyName))
            {
                var matchingAssembly = loadedAssemblies.FirstOrDefault(asm => asm.GetName().Name == assemblyName);

                if (matchingAssembly != null)
                    return matchingAssembly;

                int lastIndex = Math.Max(0, assemblyName.LastIndexOf('.'));
                assemblyName = assemblyName.Substring(0, lastIndex);
            }

            return null;
        }

        public Task<string?> GetAsync(string lookup, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Get(lookup));
        }

        public Stream GetStream(string name)
        {
            throw new NotImplementedException();
        }

        public IEnumerable<string> GetAvailableResources()
        {
            throw new NotImplementedException();
        }

        public CultureInfo EffectiveCulture { get; }
    }
}
