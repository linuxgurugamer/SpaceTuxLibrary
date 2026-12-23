using Smooth.Collections;
using System;
using System.CodeDom;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

using UnityEngine.Events;
using UnityEngine.UI;
using static ButtonManager.Constants;


namespace ButtonManager
{
    // Data from mod for delegate
    /// <summary>
    /// Used to do a descending sort
    /// </summary>
    /// <typeparam name="TKey"></typeparam>
    internal class DecendingComparer<TKey> : IComparer<string>
    {
        public int Compare(string x, string y)
        {
            return y.CompareTo(x);
        }
    }

    /// <summary>
    /// List of delegates for a button use in a specific scene
    /// </summary>
    internal class SceneButton
    {
        internal int id;
        internal string buttonObjectName;
        internal GameScenes scene;
        internal UnityAction sceneDelegateMethod;


        //internal int index;
        internal IEnumerator<KeyValuePair<string, ModDelegateDefinition>> listEnumerator;

        internal SortedList<string, ModDelegateDefinition> sortedListRef;

        internal SceneButton(Button btn, UnityAction sceneDelegateMethod, int id)
        {
            this.buttonObjectName = btn.gameObject.name;
            scene = HighLogic.LoadedScene;

            var comparer = System.Collections.Generic.Comparer<string>.Create((x, y) => y.CompareTo(x));

            sortedListRef = new SortedList<string, ModDelegateDefinition>(comparer);
            this.id = id;
            this.sceneDelegateMethod = sceneDelegateMethod;
        }

        internal string UniqueKey { get { return scene.ToString() + ":" + buttonObjectName; } }

        internal static string GetUniqueKey(GameScenes scene, string buttonObjectName)
        {
            return scene.ToString() + ":" + buttonObjectName;
        }
        internal void resortList()
        {
            List<ModDelegateDefinition> tmpList = new List<ModDelegateDefinition>();

            foreach (var b in this.sortedListRef)
                tmpList.Add(b.Value);
            this.sortedListRef.Clear();
            foreach (var b in tmpList)
            {
                this.sortedListRef.Add(b.SortKey, b);
            }
        }
    }


    public class BtnManager
    {
        #region Statics
        static BtnManager instance;
         

        // All active buttons in a scene 
        static internal Dictionary<string, SceneButton> activeSceneButtons = new Dictionary<string, SceneButton>();

        // All buttons ever initialized with this mod
        static internal Dictionary<string, SceneButton> allButtonsRef = new Dictionary<string, SceneButton>();

        // All delegates ever initialized
        static internal Dictionary<string, ModDelegateDefinition> allDelegateRef = new Dictionary<string, ModDelegateDefinition>();

        // All delegates ever saved
        static internal Dictionary<string, ModDelegateDefinition> allSavedDelegateRef = new Dictionary<string, ModDelegateDefinition>();

        static internal SceneButton activeButtonListForScene = null;
        //static internal int activeDelegateCnt;

        static string[] delegateIdToSceneButton = new string[Constants.MAX_BUTTONS];

        //static int id = -1;
        static bool eventInitialized = false;
        static UnityAction launchDelegate;
        #endregion

        /// <summary>
        /// True if debug mode is on; false when there is no game loaded (main menu)
        /// </summary>
        internal static bool DebugMode
        {
            get { return HighLogic.CurrentGame != null && HighLogic.CurrentGame.Parameters.CustomParams<BM>().debugMode; }
        }


        /// <summary>
        /// Initialize the GameEvents if not initialized.
        /// </summary>
        void InitEvent()
        {
            if (!eventInitialized)
            {
                GameEvents.onGameSceneLoadRequested.Add(onGameSceneLoadRequested);
            }
            eventInitialized = true;
        }

        /// <summary>
        /// Whenever a game scene load is changed,  clear out all the scene-specific stuff
        /// </summary>
        /// <param name="gs">scene being changed so, not use here</param>
        void onGameSceneLoadRequested(GameScenes gs)
        {
            #region NO_LOCALIZATION
            if (DebugMode)
                Log.Detail("onGameSceneLoadRequested, clearing out all data");

            activeSceneButtons.Clear();
        }

        /// <summary>
        /// Initializes the listener for a mod, passing in needed information
        /// </summary>
        /// <param name="button">Game button</param>
        /// <param name="gameDelegateMethod">Method from the game which will be the last delegate called if all previous button delegates continue to call the NextDelegate method</param>
        /// <param name="modName"></param>
        public static void InitializeListener(UnityEngine.UI.Button button, UnityAction gameDelegateMethod, string modName = null)
        {
            if (instance == null)
            {
                instance = new BtnManager();
                instance.InitEvent();
            }
            if (DebugMode && modName != null)
                Log.Detail("InitializeListener: " + modName);

            // If already in this scene, just return, will happen if another mod has already initialized it
            if (activeSceneButtons.ContainsKey(SceneButton.GetUniqueKey(HighLogic.LoadedScene, button.gameObject.name))) return;

            int delegateId = activeSceneButtons.Count;
            if (delegateId >= Constants.MAX_BUTTONS)
            {
                Log.Error("InitializeListener: too many buttons in this scene (maximum " + Constants.MAX_BUTTONS + "), ignoring " + button.gameObject.name);
                return;
            }

            SceneButton sb = new SceneButton(button, gameDelegateMethod, delegateId);
            activeSceneButtons.Add(sb.UniqueKey, sb);
            if (!allButtonsRef.ContainsKey(sb.UniqueKey))
                allButtonsRef.Add(sb.UniqueKey, sb);

            button.onClick.RemoveAllListeners();

            // Each button gets its own delegate, which passes its id on to DelegateCall
            delegateIdToSceneButton[delegateId] = sb.UniqueKey;
            launchDelegate = new UnityAction(() => DelegateCall(delegateId));
            button.onClick.AddListener(launchDelegate);
        }
        /// <summary>
        /// Adds a new listener to a specified button
        /// </summary>
        /// <param name="button">Game button</param>
        /// <param name="delegateMethod">Method to call in the mod when this button is pressed</param>
        /// <param name="modName"></param>
        /// <param name="modDisplayName"></param>
        /// <param name="priority"></param>
        /// <returns>delegateID assigned to this listener</returns>
        public static int AddListener(UnityEngine.UI.Button button, UnityAction delegateMethod, string modName, string modDisplayName, int priority = 5)
        {
            if (DebugMode)
                Log.Detail("AddListener: " + modName);

            string uniqueKey = SceneButton.GetUniqueKey(HighLogic.LoadedScene, button.gameObject.name);
            if (!activeSceneButtons.ContainsKey(uniqueKey))
            {
                Log.Error("Unknown button passed in to AddListener");
                return -1;
            }

            priority = Math.Max(Math.Min(priority, 10), 1);

            var bd = new ModDelegateDefinition(button, activeSceneButtons[uniqueKey].sortedListRef.Count, priority, delegateMethod, modName, modDisplayName);

            if (allSavedDelegateRef.ContainsKey(bd.UniqueKey))
            {
                bd.userPriority = Math.Max(Math.Min(allSavedDelegateRef[bd.UniqueKey].userPriority, ModDelegateDefinition.MAX_USER_PRIORITY), ModDelegateDefinition.MIN_USER_PRIORITY);
                allSavedDelegateRef.Remove(bd.UniqueKey);
            }
            Log.Info("AddListener 2");

            if (allDelegateRef.ContainsKey(bd.UniqueKey))
            {
                Log.Info("AddListener 2.1");
                var oldBd = allDelegateRef[bd.UniqueKey];
                oldBd.UpdateButton(button); 
                if (oldBd.SortKey != "")
                {
                    string sortKey = oldBd.SortKey;
                    activeSceneButtons[uniqueKey].sortedListRef.Add(oldBd.SortKey, oldBd);
                }
            }
            else
            {
                Log.Info("AddListener 2.2");
                allDelegateRef.Add(bd.UniqueKey, bd);
                string sortKey = bd.SortKey;
                activeSceneButtons[uniqueKey].sortedListRef.Add(bd.SortKey, bd);
            }

            return activeSceneButtons[uniqueKey].id;
        }

        // ##################################### Delegate stuff below ######################################



        /// <summary>
        /// Simple delegate destinations 
        /// </summary>

        #region NO_LOCALIZATION
        /// <summary>
        /// The initial call when the button is pressed
        /// </summary>
        /// <param name="currentDelegateId"></param>
        static void DelegateCall(int currentDelegateId)
        {
            if (DebugMode)
                Log.Detail("DelegateCall, currentDelegateId: " + currentDelegateId);

            var scb = activeSceneButtons[delegateIdToSceneButton[currentDelegateId]];

            scb.listEnumerator = scb.sortedListRef.GetEnumerator();
            // No mod has added a listener (yet): just run the game's own action
            if (!scb.listEnumerator.MoveNext())
            {
                scb.sceneDelegateMethod();
                return;
            }

            CommonDelegateCall(scb);
        }
        /// <summary>
        /// Used to invoke the next delegate after the current one is done.  Call this instead of the 
        /// delegate for the button
        /// </summary>
        /// <param name="currentDelegateId">delegateID which was returned from the AddListener method</param>
        /// <param name="modName"></param>
        public static void InvokeNextDelegate(int currentDelegateId, string modName)
        {
            if (DebugMode)
                Log.Detail("InvokeNextDelegate: " + modName + ", currentDelegateId: " + currentDelegateId);

            var scb = activeSceneButtons[delegateIdToSceneButton[currentDelegateId]];
            if (scb.listEnumerator == null || !scb.listEnumerator.MoveNext())
            {
                scb.sceneDelegateMethod();
            }
            else
                CommonDelegateCall(scb);
        }

        /// <summary>
        /// Common code to call a delegate
        /// </summary>
        /// <param name="scb"></param>
        static void CommonDelegateCall(SceneButton scb)
        {
            //ModDelegateDefinition bdd = scb.sortedListRef.Values[scb.index];

            var bdd = scb.listEnumerator.Current.Value;
            if (DebugMode)
                Log.Detail("CommonDelegateCall mod: " + bdd.modDisplayName);

            bdd.delegateMethod();
        }
    }
}
#endregion
#endregion