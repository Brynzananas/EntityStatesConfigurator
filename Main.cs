using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using EntityStates;
using EntityStates.JunkCube;
using HG.Coroutines;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using MonoMod.Utils;
using Newtonsoft.Json.Utilities;
using R2API.Utils;
using Rewired.Utils.Classes.Utility;
using RoR2;
using RoR2.ContentManagement;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Security.Permissions;
using static Rewired.InputMapper;
using static RoR2.MasterSpawnSlotController;

[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
[assembly: HG.Reflection.SearchableAttribute.OptIn]
[assembly: HG.Reflection.SearchableAttribute.OptInAttribute]
[module: UnverifiableCode]
#pragma warning disable CS0618
#pragma warning restore CS0618
namespace EntityStatesConfigurator
{
    [BepInPlugin(ModGuid, ModName, ModVer)]
    [BepInDependency(ModCompatabilities.RiskOfOptionsCompatability.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [System.Serializable]
    public class EntityStatesConfiguratorPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.brynzananas.entitystatesconfigurator";
        public const string ModName = "Entity States Configurator";
        public const string ModVer = "1.0.0";
        public static HashSet<MethodInfo> methodInfos = new HashSet<MethodInfo>();
        //public static HashSet<Type> types = new HashSet<Type>();
        public static ManualLogSource Log { get; private set; }
        public static ConfigFile configFile { get; private set; }
        public static bool riskOfOptionsEnabled { get; private set; }
        public static Dictionary<Type, string> names = [];
        public static Dictionary<Type, Dictionary<string, ConfigEntryBase>> keyValuePairs = new Dictionary<Type, Dictionary<string, ConfigEntryBase>>();
        private static bool _debug;
        public static bool debug
        {
            get => _debug;
            set
            {
                if (value == _debug) return;
                _debug = value;
                if (value)
                {
                    On.RoR2.EntityStateMachine.SetState += EntityStateMachine_SetState;
                }
                else
                {
                    On.RoR2.EntityStateMachine.SetState -= EntityStateMachine_SetState;
                }
            }
        }
        private static void EntityStateMachine_SetState(On.RoR2.EntityStateMachine.orig_SetState orig, EntityStateMachine self, EntityState newState)
        {
            orig(self, newState);
            Log.LogMessage("Set state for " + self + " to " + newState);
        }
        [ConCommand(commandName = "entitystatesconfigurator_debug", flags = ConVarFlags.None)]
        public static void CCDebug(ConCommandArgs args)
        {
            debug = args.GetArgBool(0);
            if (debug)
            {
                Log.LogMessage("Enabled debug");
            }
            else
            {
                Log.LogMessage("Disabled debug");
            }
        }
        public void Awake()
        {
            Log = Logger;
            configFile = Config;
            riskOfOptionsEnabled = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(ModCompatabilities.RiskOfOptionsCompatability.GUID);
            RoR2Application.onLoadFinished += OnLoadFinished;
        }
        private void OnLoadFinished()
        {
            configFile.SaveOnConfigSet = false;
            Log.LogMessage("Begin configuring entity states");
            System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
            ParallelCoroutine loadCoroutine = new ParallelCoroutine();
            loadCoroutine.Add(Thread());
            IEnumerator runLoadCoroutine()
            {
                yield return loadCoroutine;
                Log.LogMessage("Finished configuring entity states. Time took: " + stopwatch.ElapsedMilliseconds + "ms");
                stopwatch.Stop();
                configFile.SaveOnConfigSet = true;
                configFile.Save();
            }
            RoR2Application.instance.StartCoroutine(runLoadCoroutine());
            

        }
        private static IEnumerator Thread()
        {
            foreach (Type type2 in ContentManager.entityStateTypes)
            {
                //Log.LogMessage("IL hooking class: " + type2.Namespace + "." + type2.Name);
                MethodInfo[] methodInfos = type2.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.GetProperty | BindingFlags.SetProperty);
                try
                {
                    foreach (MethodInfo methodInfo in methodInfos)
                    {
                        if (methodInfo.ContainsGenericParameters || methodInfo.IsGenericMethod || methodInfo.IsConstructedGenericMethod || methodInfo.IsGenericMethodDefinition || EntityStatesConfiguratorPlugin.methodInfos.Contains(methodInfo)) continue;
                        EntityStatesConfiguratorPlugin.methodInfos.Add(methodInfo);
                        if (methodInfo.GetMethodBody() == null) continue;
                        DynamicMethodDefinition dmd = new DynamicMethodDefinition(methodInfo);
                        ILContext il = new ILContext(dmd.Definition);
                        new DisplayClass<float>(il, methodInfo, "maxHealth");
                        new DisplayClass<float>(il, methodInfo, "maxBarrier");
                        new DisplayClass<float>(il, methodInfo, "regen");
                        new DisplayClass<float>(il, methodInfo, "maxShield");
                        new DisplayClass<float>(il, methodInfo, "moveSpeed");
                        new DisplayClassStat(il, methodInfo, "moveSpeedStat", "moveSpeed");
                        new DisplayClass<float>(il, methodInfo, "acceleration");
                        new DisplayClass<float>(il, methodInfo, "jumpPower");
                        new DisplayClass<int>(il, methodInfo, "maxJumpCount");
                        new DisplayClass<float>(il, methodInfo, "maxJumpHeight");
                        new DisplayClass<float>(il, methodInfo, "damage");
                        new DisplayClassStat(il, methodInfo, "damageStat", "damage");
                        new DisplayClass<float>(il, methodInfo, "attackSpeed");
                        new DisplayClassStat(il, methodInfo, "attackSpeedStat", "attackSpeed");
                        new DisplayClass<float>(il, methodInfo, "crit");
                        new DisplayClassStat(il, methodInfo, "critStat", "crit");
                        new DisplayClass<float>(il, methodInfo, "critMultiplier");
                        new DisplayClass<float>(il, methodInfo, "bleedChance");
                        new DisplayClass<float>(il, methodInfo, "armor");
                        new DisplayClass<float>(il, methodInfo, "critHeal");
                    }
                }
                catch
                {

                }
            }
            yield return null;
        }
        private class DisplayClass<T>
        {
            public string name;
            private bool isFloat;
            public DisplayClass(ILContext iLContext, MethodInfo methodInfo, string name)
            {
                this.name = name;
                isFloat = typeof(T) == typeof(float);
                try
                {
                    Handle<T>(iLContext, methodInfo);
                }
                catch
                {

                }
            }
            private void Handle<T>(ILContext iLContext, MethodInfo methodInfo)
            {
                ILCursor c = new ILCursor(iLContext);
                if (c.TryGotoNext(MoveType.After,
                    x => x.MatchCall<EntityState>("get_characterBody"),
                    x => x.MatchCallvirt<CharacterBody>("get_" + name)
                    ))
                {
                    Type type = methodInfo.DeclaringType;
                    if (isFloat)
                    {
                        ConfigEntry<float> configEntry = CreateConfig(type, name, 1f, "", true);
                    }
                    else
                    {
                        ConfigEntry<int> configEntry = CreateConfig(type, name, 1, "", true);
                    }
                    //Log.LogMessage("IL hooking method: " + methodInfo + " for: " + name);
                    try
                    {
                        ILHook hook = new ILHook(methodInfo, new ILContext.Manipulator(Handle2));
                    }
                    catch
                    {

                    }
                }
            }
            private void Handle2(ILContext iLContext)
            {
                ILCursor c = new ILCursor(iLContext);
                while (c.TryGotoNext(MoveType.After,
                        x => x.MatchCall<EntityState>("get_characterBody"),
                        x => x.MatchCallvirt<CharacterBody>("get_" + name)
                    ))
                {
                    c.Emit(OpCodes.Ldarg_0);
                    if (isFloat)
                    {
                        c.EmitDelegate(HandleFloat);
                    }
                    else
                    {
                        c.EmitDelegate(HandleInt);

                    }
                }
            }
            private float HandleFloat(float value, EntityState entityState)
            {
                Type type = entityState.GetType();
                if (debug) Log.LogMessage("Called " + value + " " + name + " from " + type.Namespace + type.Name);
                if (keyValuePairs.TryGetValue(type, out var dict) && dict.TryGetValue(name, out var configEntryBase))
                {
                    ConfigEntry<float> configEntry = configEntryBase as ConfigEntry<float>;
                    value *= configEntry.Value;
                }
                return value;
            }
            private int HandleInt(int value, EntityState entityState)
            {
                Type type = entityState.GetType();
                if (keyValuePairs.TryGetValue(type, out var dict) && dict.TryGetValue(name, out var configEntryBase))
                {
                    ConfigEntry<int> configEntry = configEntryBase as ConfigEntry<int>;
                    value *= configEntry.Value;
                }
                return value;
            }
        }
        private class DisplayClassStat
        {
            public string name;
            public string name2;
            public DisplayClassStat(ILContext iLContext, MethodInfo methodInfo, string name, string name2)
            {
                this.name = name;
                this.name2 = name2;
                try
                {
                    Handle(iLContext, methodInfo);
                }
                catch
                {

                }
            }
            private void Handle(ILContext iLContext, MethodInfo methodInfo)
            {
                ILCursor c = new ILCursor(iLContext);
                if (c.TryGotoNext(MoveType.After,
                    x => x.MatchLdarg(0),
                    x => x.MatchLdfld<BaseState>(name)
                    ))
                {
                    Type type = methodInfo.DeclaringType;
                    ConfigEntry<float> configEntry = CreateConfig(type, name2, 1f, "", true);
                    //Log.LogMessage("IL hooking method: " + methodInfo + ". for: " + name);
                    try
                    {
                        ILHook hook = new ILHook(methodInfo, new ILContext.Manipulator(Handle2));
                    }
                    catch
                    {

                    }
                }
            }
            private void Handle2(ILContext iLContext)
            {
                ILCursor c = new ILCursor(iLContext);
                while (c.TryGotoNext(MoveType.After,
                        x => x.MatchLdarg(0),
                        x => x.MatchLdfld<BaseState>(name)
                    ))
                {
                    c.Emit(OpCodes.Ldarg_0);
                    c.EmitDelegate(Handle3);
                }
            }
            private float Handle3(float value, EntityState entityState)
            {
                Type type = entityState.GetType();
                if (debug) Log.LogMessage("Called " + value + " " + name + " from " + type.Namespace + type.Name);
                if (keyValuePairs.TryGetValue(type, out var dict) && dict.TryGetValue(name, out var configEntryBase))
                {
                    ConfigEntry<float> configEntry = configEntryBase as ConfigEntry<float>;
                    value *= configEntry.Value;
                }
                return value;
            }
        }
        private static char[] forbiddenCharacters = { '\n', '\t', '\"', '\'', '[', ']' };
        private static string HandleString(string @string, Type type)
        {
            if (@string.IsNullOrWhiteSpace()) return @string;
            foreach (char forbiddenCharacter in forbiddenCharacters)
            {
                while (@string.Contains(forbiddenCharacter))
                {
                    @string = @string.Replace(forbiddenCharacter, ' ');
                }
            }
            @string.Trim();
            int namesCount = 0;
            while (names.ContainsValue(@string + (namesCount == 0 ? "" : namesCount)))
            {
                namesCount++;
            }
            @string += (namesCount == 0 ? "" : namesCount);
            names.Add(type, @string);
            return @string;
        }
        private static ConfigEntry<T> CreateConfig<T>(Type type, string key, T defaultValue, string description, bool enableRiskOfOptions)
        {
            string name = names.ContainsKey(type) ? names[type] : HandleString(type.Namespace + "." + type.Name, type);
            if (name.IsNullOrWhiteSpace()) return null;
            ConfigDefinition configDefinition = new ConfigDefinition(name, key);
            if (keyValuePairs.TryGetValue(type, out var dict) && dict.TryGetValue(key, out var conf))
            {
                return conf as ConfigEntry<T>;
            }
            ConfigDescription configDescription = new ConfigDescription(description);
            ConfigEntry<T> entry = configFile.Bind(configDefinition, defaultValue, configDescription);
            if (keyValuePairs.ContainsKey(type))
            {
                Dictionary<string, ConfigEntryBase> keyValuePairs2 = keyValuePairs[type];
                keyValuePairs2.Add(key, entry);
            }
            else
            {
                Dictionary<string, ConfigEntryBase> keyValuePairs2 = [];
                keyValuePairs2.Add(key, entry);
                keyValuePairs.Add(type, keyValuePairs2);

            }
            if (enableRiskOfOptions && riskOfOptionsEnabled) ModCompatabilities.RiskOfOptionsCompatability.AddConfig(entry);
            return entry;
        }
    }
}