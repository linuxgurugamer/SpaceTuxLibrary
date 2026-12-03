using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace EngineRatioScanner
{
    // Main menu is reached after the part loader and ModuleManager have finished.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class EngineRatioScanner : MonoBehaviour
    {
        private static bool scanned;
        public static bool IsReady { get; private set; }
        public static IReadOnlyList<TankMixture> Ratios { get; private set; } =
            Array.AsReadOnly(new TankMixture[0]);
        private readonly List<TankMixture> results = new List<TankMixture>();

        public sealed class TankResource
        {
            public string Name { get; private set; }
            public double FuelRatio { get; private set; }
            public double LitersPerUnit { get; private set; }
            public double Density { get; private set; }
            public bool DensityKnown { get; private set; }
            public double UnitFraction { get; private set; }
            public double VolumeFraction { get; private set; }
            public double MassFraction { get; private set; }
            public double UnitsPer1000Liters { get; private set; }

            internal TankResource(string name, double ratio, double liters, double density,
                bool known, double totalUnits, double totalVolume, double totalMass)
            {
                Name = name;
                FuelRatio = ratio;
                LitersPerUnit = liters;
                Density = density;
                DensityKnown = known;
                UnitFraction = ratio / totalUnits;
                VolumeFraction = ratio * liters / totalVolume;
                MassFraction = totalMass > 0 ? ratio * density / totalMass : double.NaN;
                UnitsPer1000Liters = 1000 * ratio / totalVolume;
            }
        }

        public sealed class TankMixture
        {
            public IReadOnlyList<TankResource> Resources { get; private set; }
            public int Occurrences { get; private set; }
            public string Label { get; private set; }

            internal TankMixture(TankResource[] resources, int occurrences)
            {
                Resources = Array.AsReadOnly(resources);
                Occurrences = occurrences;
                Label = string.Join(" : ", resources.Select(r => r.Name + " " + RatioText(r.FuelRatio)));
            }
        }
        private readonly Dictionary<string, double> volumes = new Dictionary<string, double>(StringComparer.Ordinal);
        private int mixtures;
        private readonly SortedDictionary<string, Mixture> uniqueMixtures = new SortedDictionary<string, Mixture>(StringComparer.Ordinal);

        private sealed class Mixture
        {
            internal FuelRatio[] Fuels;
            internal int Count;
        }
        private int warnings;

        private sealed class FuelRatio
        {
            internal string Name;
            internal double Ratio;
            internal double Liters;
            internal double Density;
            internal bool Known;
        }

        private void Start()
        {
            if (scanned) return;
            scanned = true;
            try
            {
                Scan();
                Ratios = Array.AsReadOnly(results.ToArray());
                IsReady = true;
            }
            catch (Exception e)
            {
                Warn("Scan failed: " + e);
            }
        }

        private static void Log(string message)
        {
            Debug.Log("[FuelSwitchConfigurator:EngineRatios] " + message);
        }

        private void Warn(string message)
        {
            warnings++;
            Debug.LogWarning("[FuelSwitchConfigurator:EngineRatios] " + message);
        }

        private static string F(double value)
        {
            return value.ToString("G12", CultureInfo.InvariantCulture);
        }

        private static string RatioText(double value)
        {
            return value.ToString("F2", CultureInfo.InvariantCulture);
        }

        private static bool Positive(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && value > 0 && !double.IsInfinity(value);
        }

        private static string Normalize(string name)
        {
            return (name ?? "").Replace('_', '.');
        }

        private void Scan()
        {
            string path = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/ModuleManager.ConfigCache");
            ConfigNode cache = null;
            if (File.Exists(path))
            {
                try { cache = ConfigNode.Load(path); }
                catch (Exception e) { Warn("Cannot read ModuleManager cache: " + e.Message); }
            }
            ConfigNode[] parts = cache == null ? GameDatabase.Instance.GetConfigNodes("PART")
                : cache.GetNodes("UrlConfig").SelectMany(n => n.GetNodes("PART")).ToArray();
            ConfigNode[] definitions = cache == null ? GameDatabase.Instance.GetConfigNodes("RESOURCE_DEFINITION")
                : cache.GetNodes("UrlConfig").SelectMany(n => n.GetNodes("RESOURCE_DEFINITION")).ToArray();
            foreach (ConfigNode definition in definitions)
            {
                string name = definition.GetValue("name");
                double volume;
                if (!string.IsNullOrEmpty(name) && Positive(definition.GetValue("volume"), out volume))
                    volumes[name] = volume;
            }
            var byName = parts.ToLookup(n => Normalize(n.GetValue("name")), StringComparer.Ordinal);
            int engines = 0;
            Log("BEGIN scan; ratios are resource units; density is tonnes/unit; capacity is liters/unit.");
            Log("Source: " + (cache == null ? "GameDatabase" : "ModuleManager.ConfigCache") + "; tank reference volume = 1000 L. IntakeAir and ElectricCharge excluded before normalization.");
            foreach (AvailablePart available in PartLoader.LoadedPartsList)
            {
                if (available == null || available.partPrefab == null) continue;
                try
                {
                    Part prefab = available.partPrefab;
                    string label = available.name + " (" + available.title + ")";
                    bool isEngine = false;
                    int index = 0;
                    foreach (ModuleEngines engine in prefab.Modules.OfType<ModuleEngines>())
                    {
                        isEngine = true;
                        index++;
                        string context = label + " / engine " + index + " / " + engine.engineID + " / loaded default";
                        if (engine.propellants == null) { Warn(context + ": no propellants"); continue; }
                        Report(context, engine.propellants.Select(p => new FuelRatio { Name = p.name, Ratio = p.ratio }));
                    }
                    if (!isEngine) continue;
                    engines++;
                    ConfigNode[] matches = byName[Normalize(available.name)].ToArray();
                    if (matches.Length != 1)
                    {
                        Warn(label + ": cannot uniquely locate part config; variants not scanned.");
                        continue;
                    }
                    foreach (ConfigNode module in matches[0].GetNodes("MODULE"))
                    {
                        string moduleName = module.GetValue("name") ?? "unknown";
                        // RealFuels CONFIG, B9 SUBTYPE/MODULE/DATA, and other explicit
                        // nested propellant lists. Base modules are already scanned above.
                        foreach (ConfigNode child in module.nodes)
                            ScanVariant(child, label + " / " + moduleName);
                        if (moduleName == "FuelConfiguration")
                            ScanFuelConfiguration(module, label + " / " + moduleName);
                    }
                }
                catch (Exception e)
                {
                    Warn(available.name + ": " + e.Message);
                }
            }
            Log("Unique fuel mixture summary:");
            int number = 0;
            foreach (Mixture mixture in uniqueMixtures.Values)
            {
                Log("Mixture " + (++number) + " (" + mixture.Count + " occurrences)");
                ReportMixture(mixture.Fuels, mixture.Count);
            }
            Log("END scan: " + engines + " engine parts; " + mixtures + " mixture occurrences; "
                + uniqueMixtures.Count + " unique mixtures; " + (mixtures - uniqueMixtures.Count)
                + " duplicates omitted; " + warnings + " warnings.");
        }

        private void ScanVariant(ConfigNode node, string context)
        {
            string name = node.GetValue("name") ?? node.GetValue("engineID") ?? node.GetValue("title") ?? "";
            context += " / " + node.name + (name.Length == 0 ? "" : " " + name);
            ConfigNode[] propellants = node.GetNodes("PROPELLANT");
            if (propellants.Length > 0)
            {
                var ratios = new List<FuelRatio>();
                foreach (ConfigNode propellant in propellants)
                {
                    double ratio;
                    if (!Positive(propellant.GetValue("ratio"), out ratio) || string.IsNullOrEmpty(propellant.GetValue("name")))
                    {
                        Warn(context + ": incomplete or invalid propellant declaration; cannot calculate variant.");
                        return;
                    }
                    ratios.Add(new FuelRatio { Name = propellant.GetValue("name"), Ratio = ratio });
                }
                Report(context + " [declared variant list; inheritance not resolved]", ratios);
            }
            foreach (ConfigNode child in node.nodes)
                if (child.name != "PROPELLANT") ScanVariant(child, context);
        }

        private void ScanFuelConfiguration(ConfigNode node, string context)
        {
            context += " / " + (node.GetValue("fuelConfigurationName") ?? "unnamed");
            string[] names = (node.GetValue("fuels") ?? "").Split(',');
            string[] values = (node.GetValue("ratios") ?? "").Split(',');
            if (names.Length != values.Length) { Warn(context + ": mismatched fuels and ratios"); return; }
            var ratios = new List<FuelRatio>();
            for (int i = 0; i < names.Length; i++)
            {
                double ratio;
                if (names[i].Trim().Length == 0 || !Positive(values[i], out ratio))
                { Warn(context + ": invalid fuel ratio"); return; }
                ratios.Add(new FuelRatio { Name = names[i].Trim(), Ratio = ratio });
            }
            Report(context + " [declared FuelConfiguration]", ratios);
        }

        private double LitersPerUnit(string name, out bool estimated)
        {
            double volume;
            estimated = !volumes.TryGetValue(name, out volume);
            if (!estimated) return volume;
            // Match the configurator's existing resource-volume conventions.
            switch (name)
            {
                case "LiquidFuel": case "Oxidizer": case "MonoPropellant": case "SolidFuel": case "Ore": return 5;
                default: return 1;
            }
        }

        private void Report(string context, IEnumerable<FuelRatio> input)
        {
            // IntakeAir and ElectricCharge are not included in generated propellant mixtures.
            // Filter before normalization so equivalent stored mixtures deduplicate.
            FuelRatio[] fuels = input.Where(f => !string.Equals(f.Name, "IntakeAir",
                StringComparison.OrdinalIgnoreCase) && !string.Equals(f.Name, "ElectricCharge",
                StringComparison.OrdinalIgnoreCase)).ToArray();
            if (fuels.Length == 0) return;
            if (fuels.Any(f => string.IsNullOrEmpty(f.Name) || !(f.Ratio > 0) || double.IsInfinity(f.Ratio)))
            { Warn(context + ": missing or invalid propellant ratios"); return; }
            fuels = fuels.GroupBy(f => f.Name, StringComparer.Ordinal)
                .Select(g => new FuelRatio { Name = g.Key, Ratio = g.Sum(f => f.Ratio) }).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
            double sum = fuels.Sum(f => f.Ratio);
            if (!(sum > 0) || double.IsInfinity(sum))
            { Warn(context + ": invalid total ratio"); return; }
            // Normalize and round to six decimal places to absorb float noise.
            // Length-prefix resource names to avoid ambiguous keys.
            string key = string.Join("|", fuels.Select(f => f.Name.Length + ":" + f.Name + "="
                + (f.Ratio / sum).ToString("F6", CultureInfo.InvariantCulture)));
            mixtures++;
            Mixture mixture;
            if (uniqueMixtures.TryGetValue(key, out mixture))
                mixture.Count++;
            else
                uniqueMixtures.Add(key, new Mixture { Fuels = fuels, Count = 1 });
        }

        private void ReportMixture(FuelRatio[] fuels, int count)
        {
            Log("  Stored fuel unit ratio: " + string.Join(" : ", fuels.Select(f => f.Name + "=" + RatioText(f.Ratio))));
            foreach (FuelRatio fuel in fuels)
            {
                bool estimated;
                fuel.Liters = LitersPerUnit(fuel.Name, out estimated);
                PartResourceDefinition definition = PartResourceLibrary.Instance.GetDefinition(fuel.Name);
                fuel.Known = definition != null && definition.density >= 0 && !double.IsInfinity(definition.density);
                if (fuel.Known) fuel.Density = definition.density;
                if (!fuel.Known) Warn("Unknown density for " + fuel.Name);
                Log("  " + fuel.Name + ": " + F(fuel.Liters) + " L/unit" + (estimated ? " (fallback)" : "")
                    + "; density=" + (fuel.Known ? F(fuel.Density) + " t/unit" : "unknown"));
            }
            double totalUnits = fuels.Sum(f => f.Ratio);
            double totalVolume = fuels.Sum(f => f.Ratio * f.Liters);
            double totalMass = fuels.Sum(f => f.Ratio * f.Density);
            if (!(totalVolume > 0) || double.IsInfinity(totalVolume) || double.IsInfinity(totalUnits))
            { Warn("Invalid mixture volume"); return; }
            bool massKnown = fuels.All(f => f.Known) && totalMass > 0 && !double.IsInfinity(totalMass);
            results.Add(new TankMixture(fuels.Select(f => new TankResource(f.Name, f.Ratio,
                f.Liters, f.Density, f.Known, totalUnits, totalVolume,
                massKnown ? totalMass : double.NaN)).ToArray(), count));
            foreach (FuelRatio fuel in fuels)
            {
                Log("  Tank " + fuel.Name + ": unit%=" + RatioText(100 * fuel.Ratio / totalUnits)
                    + "; volume%=" + RatioText(100 * fuel.Ratio * fuel.Liters / totalVolume)
                    + "; mass%=" + (massKnown ? RatioText(100 * fuel.Ratio * fuel.Density / totalMass) : "n/a")
                    + "; units/1000L=" + RatioText(1000 * fuel.Ratio / totalVolume));
            }
        }
    }
}
