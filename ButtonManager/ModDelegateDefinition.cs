using KSP.IO;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine.Events;
using UnityEngine.UI;
using static ButtonManager.Constants;

namespace ButtonManager
{
    /// <summary>
    /// This stores all the data for a specific mod for a specific button
    /// It also containts the methods used to save and load the userPriority
    /// </summary>
    internal class ModDelegateDefinition
    {

        internal int entryOrder;
        internal int priority;
        internal int userPriority;
        internal UnityEngine.UI.Button button;
        internal string buttonName;
        internal UnityAction delegateMethod;
        internal string modName;
        internal string modDisplayName;
        internal GameScenes scene;

        internal const int MIN_USER_PRIORITY = 0;
        internal const int MAX_USER_PRIORITY = 99;

        internal void UpdateButton(Button button)
        {
            this.button = button;
            this.buttonName = button.gameObject.name;
        }

        /// <summary>
        /// Instantiates new ButtonDelegate, adds to savedbuttons if not there yet
        /// </summary>
        /// <param name="button"></param>
        /// <param name="id"></param>
        /// <param name="priority"></param>
        /// <param name="delegateMethod"></param>
        /// <param name="modName"></param>
        /// <param name="modDisplayName"></param>
        internal ModDelegateDefinition(UnityEngine.UI.Button button, int entryOrder, int priority, UnityAction delegateMethod, string modName, string modDisplayName)
        {
            this.button = button;
            this.buttonName = button.gameObject.name;
            this.entryOrder = entryOrder;
            this.priority = priority;
            userPriority = priority;
            this.delegateMethod = delegateMethod;
            this.modName = modName;
            this.modDisplayName = modDisplayName;
            this.scene = HighLogic.LoadedScene;

            Log.Info("button: " + button.gameObject.name);
        }
        internal ModDelegateDefinition(int userPriority, string modName, GameScenes scene, string buttonName)
        {
            this.userPriority = userPriority;
            this.modName = modName;
            this.scene = scene;
            this.buttonName = buttonName;
        }

        /// <summary>
        /// Generates a key used for sorting
        /// </summary>
        internal string SortKey { get { return userPriority.ToString("D2") + ":" + (99 - entryOrder).ToString("D2") + ":" + buttonName + ":" + modName + ":" + scene.ToString(); } }

        /// <summary>
        /// Generates a unique key for each entry
        /// </summary>
        internal string UniqueKey { get { return GetUniqueKey(scene, buttonName, modName); } }

        internal static string GetUniqueKey(GameScenes scene, string buttonName, string modName)
        {
            return scene.ToString() + ":" + buttonName + ":" + modName;
        }

        /// <summary>
        /// Saves the user priority set for all buttons
        /// </summary>

        #region NO_LOCALIZATION
        /// <param name="allDelegateRef">Delegates registered in this session</param>
        /// <param name="allSavedDelegateRef">Delegates loaded from the file that were not registered (yet) in this session; kept so their priority is not lost</param>
        internal static void SaveUserPriority(Dictionary<string, ModDelegateDefinition> allDelegateRef, Dictionary<string, ModDelegateDefinition> allSavedDelegateRef)
        {
            if (BtnManager.DebugMode)
                Log.Detail("SaveUserPriority");
            ConfigNode node = new ConfigNode(Constants.MODNAME);
            foreach (var a in allDelegateRef.Values)
                AddSaveNode(node, a);
            foreach (var a in allSavedDelegateRef.Values)
                if (!allDelegateRef.ContainsKey(a.UniqueKey))
                    AddSaveNode(node, a);
            ConfigNode file = new ConfigNode();
            file.AddNode(Constants.MODNAME, node);
            file.Save(KSPUtil.ApplicationRootPath + Constants.SAVED_PRIORITIES_FILE);
        }

        static void AddSaveNode(ConfigNode node, ModDelegateDefinition a)
        {
            ConfigNode buttonNode = new ConfigNode("BUTTON");
            buttonNode.AddValue("userPriority", a.userPriority);
            buttonNode.AddValue("modName", a.modName);
            buttonNode.AddValue("scene", a.scene);
            buttonNode.AddValue("button", a.buttonName);
            node.AddNode(buttonNode);
        }

        /// <summary>
        /// Load the saved priorities
        /// </summary>
        /// <returns></returns>
        internal static Dictionary<string, ModDelegateDefinition> LoadUserPriority()
        {
            Log.Info("LoadUserPriority");
            Dictionary<string, ModDelegateDefinition> allSavedDelegateRef = new Dictionary<string, ModDelegateDefinition>();
            if (System.IO.File.Exists(KSPUtil.ApplicationRootPath + Constants.SAVED_PRIORITIES_FILE))
            {
                ConfigNode file = ConfigNode.Load(KSPUtil.ApplicationRootPath + Constants.SAVED_PRIORITIES_FILE);
                ConfigNode node = file != null ? file.GetNode(Constants.MODNAME) : null;
                if (node == null)
                    return allSavedDelegateRef;
                foreach (var buttonNode in node.GetNodes())
                {
                    int userPriority = 0;
                    string modName = buttonNode.GetValue("modName");
                    string buttonName = buttonNode.GetValue("button");
                    GameScenes scene = GameScenes.CREDITS;

                    // Entries written by older versions have no button name and can never be matched to a button
                    if (!buttonNode.TryGetValue("userPriority", ref userPriority) || modName == null || buttonName == null ||
                        !buttonNode.TryGetEnum("scene", ref scene, GameScenes.CREDITS))
                    {
                        Log.Info("Skipping incomplete entry in " + Constants.SAVED_PRIORITIES_FILE + ": " + buttonNode.ToString().Replace("\n", " "));
                        continue;
                    }

                    ModDelegateDefinition mdd = new ModDelegateDefinition(userPriority, modName, scene, buttonName);
                    Log.Info("User Priority Loaded: " + mdd.userPriority + ", modName: " + mdd.modName + ", scene: " + mdd.scene.ToString() + ",  UniqueKey: " + mdd.UniqueKey);
                    allSavedDelegateRef[mdd.UniqueKey] = mdd;
                }
            }
            return allSavedDelegateRef;
        }
        #endregion
    }
}
