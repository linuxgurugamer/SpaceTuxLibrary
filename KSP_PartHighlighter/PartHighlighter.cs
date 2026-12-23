using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Highlighting;
using KSP_Log;

namespace KSP_PartHighlighter
{
    /// <summary>
    /// A small class which will highlight specified parts in a flashing pattern. Speed is configurable
    /// </summary>
    public class PartHighlighter : MonoBehaviour
    {
        // Private fields
        #region NO_LOCALIZATION
        private static Log Log = new Log("KSP_PartHighlighter");
        #endregion

        private static PartHighlighter Instance = null;
        private static Dictionary<int, HighlightParts> hPartsLists = null;
        static int highlightCnt = 0;

        internal class HighlightParts
        {
            internal int id = -1;
            internal GameScenes loadedScene;
            internal float interval = 1.0f;
            internal float lastTimechange = Time.realtimeSinceStartup;
            internal bool highlight = false;
            internal bool alwaysOn = false;
            internal bool pause = false;

            internal Color highlightC = XKCDColors.Black;
            internal Color edgeHighlightColor = XKCDColors.Black;
            internal bool highlightActive = false;
            // True while the parts of this list are highlighted by HighlightPartsOn
            internal bool partsHighlighted = false;
            internal List<Part> highlightParts;
        }


        /// <summary>
        /// Creates a new PartHighlighter
        /// </summary>
        /// <returns>Instance of the new PartHighlighter</returns>
        public static PartHighlighter CreatePartHighlighter()
        {
            if (Instance != null)
                return Instance;
            GameObject go = new GameObject();
            Instance = go.AddComponent<PartHighlighter>();

            Instance.Startup();
            return Instance;
        }

        //
        // Separate non-static initialiation
        //
        #region NO_LOCALIZATION
        internal void Startup()
        {
            if (hPartsLists == null)
                hPartsLists = new Dictionary<int, HighlightParts>();
            if (Log == null)
                Log = new Log("KSP_PartHighlighter");
            Log.SetLevel(Log.LEVEL.DETAIL);
        }

        bool CheckInit()
        {
            if (hPartsLists == null)
            {
                Log.Error("CheckInit, module not initialized");
                Log.Error("Stack: " + Environment.StackTrace);

                return false;
            }
            return true;
        }

        bool CheckInit(int id)
        {
            if (!CheckInit()) return false;
            if (!hPartsLists.ContainsKey(id))
            {
                Log.Error("CheckInit, id not found: " + id);
                Log.Error("Stack: " + Environment.StackTrace);
                return false;
            }
            return true;
        }

        /// <summary>
        /// Create a new Highlight List with the interval and Color specified
        /// </summary>
        /// <param name="interval"></param>
        /// <param name="color"></param>
        /// <returns>HighlightList id</returns>
        public int CreateHighlightList(float interval, Color color)
        {
            int id = CreateHighlightList(interval);
            if (id >= 0)
            {
                UpdateHighlightColors(id, color);
            }
            return id;
        }

        /// <summary>
        /// Create a new HighlightList with the interval specified
        /// </summary>
        /// <param name="interval"></param>
        /// <returns>HighlightList id</returns>
        public int CreateHighlightList(float interval = 1f)
        {
            if (!CheckInit())
                return -1;
            // surround the creation with a try, just in case of any problems
            try
            {
                HighlightParts hp = new HighlightParts();

                hp.highlightParts = new List<Part>();
                hp.id = highlightCnt++;
                hp.interval = interval;
                hp.alwaysOn = (interval <= 0);
                hp.loadedScene = HighLogic.LoadedScene;
                hPartsLists.Add(hp.id, hp);
                return hp.id;
            }
            catch (Exception ex)
            {
                Log.Error("CreateHighlightList: " + ex.Message);
                return -1;
            }
        }
        #endregion

        /// <summary>
        /// Set the flash interval for the specified list
        /// </summary>
        /// <param name="id"></param>
        /// <param name="interval"></param>
        /// <returns></returns>
        public bool SetFlashInterval(int id, float interval)
        {
            if (!CheckInit(id))
                return false;

            hPartsLists[id].interval = interval;
            hPartsLists[id].alwaysOn = (interval <= 0);
            return true;
        }

        /// <summary>
        /// Pause highlighting on specified list
        /// </summary>
        /// <param name="id"></param>
        /// <param name="pause"></param>
        /// <returns></returns>
        public bool PauseHighlighting(int id, bool pause)
        {
            if (!CheckInit(id))
                return false;

            if (pause)
            {
                HighlightPartsOff(hPartsLists[id]);
            }
            else
                HighlightPartsOn(hPartsLists[id]);
            hPartsLists[id].pause = pause;
            return true;
        }

        /// <summary>
        /// Destroy the specified HighlightList
        /// </summary>
        /// <param name="id"></param>
        /// <returns>True if successful</returns>
        public bool DestroyHighlightList(int id)
        {
            if (!CheckInit(id))
                return false;

            if (hPartsLists.ContainsKey(id))
            {
                // Turn the highlighting off first, otherwise the parts stay highlighted
                HighlightPartsOff(hPartsLists[id]);
                hPartsLists.Remove(id);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Sets the highlighting active or inactive for the specified HighlightList
        /// </summary>
        /// <param name="id">HighlightList id</param>
        /// <param name="active"></param>
        /// <returns>True if successful</returns>
        public bool SetHighlighting(int id, bool active)
        {
            if (!CheckInit(id))
                return false;
            hPartsLists[id].highlightActive = active;
            return true;
        }

        /// <summary>
        /// Highlights a single part with the color and edgecolor
        /// </summary>
        /// <param name="highlightC">Main color for part highlight</param>
        /// <param name="edgeHighlightColor">Color for the edge highlight</param>
        /// <param name="p"></param>
        /// <returns>True if successful</returns>
        public bool HighlightSinglePart(Color highlightC, Color edgeHighlightColor, Part p)
        {
            if (!CheckInit())
                return false;

            try
            {
                p.SetHighlightDefault();
                p.SetHighlightType(Part.HighlightType.AlwaysOn);
                p.SetHighlight(true, false);
                p.SetHighlightColor(highlightC);
                p.highlighter.ConstantOn(edgeHighlightColor);
                p.highlighter.SeeThroughOn();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("HighlightSinglePart: " + ex.Message + " on part");
                return false;
            }
        }

        /// <summary>
        /// Index of the entry for this part, or -1. A part is matched on its persistentId, because KSP replaces
        /// the Part objects (with the same persistentId) when a vessel is rebuilt, for example after a quickload.
        /// </summary>
        int IndexOfPart(int id, Part part)
        {
            if ((object)part == null)
                return -1;
            List<Part> parts = hPartsLists[id].highlightParts;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                // A destroyed Part still has its persistentId, so (object) skips only real null entries
                if ((object)parts[i] == null)
                    continue;
                if (ReferenceEquals(parts[i], part) || parts[i].persistentId == part.persistentId)
                    return i;
            }
            return -1;
        }

        bool ListContainsPart(int id, Part part)
        {
            return IndexOfPart(id, part) >= 0;
        }

        /// <summary>
        /// Removes parts that Unity has destroyed (vessel rebuilt, part removed in the editor) from the list
        /// </summary>
        static void RemoveDestroyedParts(HighlightParts hp)
        {
            hp.highlightParts.RemoveAll(p => p == null);
        }
        /// <summary>
        /// Return true if valid id and part is in the partlist
        /// </summary>
        /// <param name="id"></param>
        /// <param name="part"></param>
        /// <returns></returns>
        public bool HighlightListContains(int id, Part part)
        {
            if (!CheckInit(id))
                return false;

            if (hPartsLists.ContainsKey(id))
            {
                if (ListContainsPart(id, part))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Adds a part to to a HighlightList
        /// </summary>
        /// <param name="id">ID of the HighlightList</param>
        /// <param name="part"></param>
        /// <returns></returns>
        public bool AddPartToHighlight(int id, Part part)
        {
            if (!CheckInit(id))
                return false;

            if (hPartsLists.ContainsKey(id))
            {
                if (ListContainsPart(id, part))
                    return false;
                HighlightParts hp = hPartsLists[id];
                hp.highlightParts.Add(part);

                if (hp.alwaysOn)
                    HighlightPartsOn(hp);
                else if (hp.partsHighlighted)
                    HighlightPart(hp, part); // the list is in its 'on' phase: light up the new part as well
            }
            return true;
        }

        /// <summary>
        /// Disable highlighting on a single part
        /// </summary>
        /// <param name="id">ID of highlight list</param>
        /// <param name="part"></param>
        /// <returns>True if successful</returns>
        public bool DisablePartHighlighting(int id, Part part)
        {
            if (!CheckInit(id))
                return false;

            int index = IndexOfPart(id, part);
            if (index >= 0)
            {
                // Remove the entry that was found, which can be an older Part object with the same persistentId
                hPartsLists[id].highlightParts.RemoveAt(index);
                try
                {
                    UnhighlightPart(part);
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Error("DisablePartHighlighting: " + ex.Message + " on part, part removed from highlight list");
                    return false;
                }
            }
            return false;
        }

        /// <summary>
        /// Disable highlighting on a single part
        /// </summary>
        /// <param name="id">ID of highlight list</param>
        /// <param name="part"></param>
        /// <returns>True if successful</returns>
        public bool RemovePartFromList(int id, Part part) => DisablePartHighlighting(id, part);
        
        /// <summary>
        /// Remove all parts from specified list
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public bool EmptyList(int id)
        {
            if (!CheckInit(id))
                return false;
            HighlightPartsOff(hPartsLists[id]);
            hPartsLists[id].highlightParts.Clear();
            return true;
        }

        void FixedUpdate()
        {
            // Copy the values: a list can be destroyed by a mod while we are busy, and the ids are not 0..Count-1
            foreach (var hp in hPartsLists.Values.ToArray())
            {
                RemoveDestroyedParts(hp);
                if (HighLogic.LoadedScene == hp.loadedScene && !hp.alwaysOn && !hp.pause)
                {
                    if (Time.realtimeSinceStartup - hp.lastTimechange >= hp.interval)
                    {
                        hp.highlight = !hp.highlight;
                        hp.lastTimechange = Time.realtimeSinceStartup;
                        if (hp.highlight)
                            HighlightPartsOn(hp);
                        else
                            HighlightPartsOff(hp);
                    }
                }
            }
        }

        /// <summary>
        /// Change the color for the specified HighlightList
        /// </summary>
        /// <param name="id">HighLishtList id</param>
        /// <param name="newHighlightColor"></param>
        /// <returns></returns>
        public bool UpdateHighlightColors(int id, Color newHighlightColor)
        {
            if (!CheckInit(id))
                return false;
            hPartsLists[id].highlightActive = true;

            hPartsLists[id].highlightC = newHighlightColor;
            hPartsLists[id].edgeHighlightColor = hPartsLists[id].highlightC;
            return true;
        }

        static void UnhighlightPart(Part part)
        {
            part.SetHighlightDefault();
            part.SetHighlight(false, false);
            part.highlighter.ConstantOff();
            part.highlighter.SeeThroughOff();
        }

        /// <summary>
        /// Highlights one part of the list; a part that cannot be highlighted (destroyed) is removed from the list
        /// </summary>
        void HighlightPart(HighlightParts hp, Part part)
        {
            try
            {
                part.SetHighlightColor(hp.highlightC);
                part.highlighter.ConstantOn(hp.edgeHighlightColor);
                part.highlighter.SeeThroughOn();
            }
            catch (Exception ex)
            {
                Log.Error("HighlightPartsOn: " + ex.Message + " on part, removing part from highlight list");
                hp.highlightParts.Remove(part);
            }
        }

        void HighlightPartsOn(HighlightParts hp)
        {
            if (hp.highlightActive)
            {
                for (int i = hp.highlightParts.Count - 1; i >= 0; i--)
                    HighlightPart(hp, hp.highlightParts[i]);
                hp.partsHighlighted = true;
            }
        }

        void HighlightPartsOff(HighlightParts hp)
        {
            if (hp.partsHighlighted)
            {
                for (int i = hp.highlightParts.Count - 1; i >= 0; i--)
                {
                    Part part = hp.highlightParts[i];
                    try
                    {
                        UnhighlightPart(part);
                    }
                    catch (Exception ex)
                    {
                        Log.Error("HighlightPartsOff: " + ex.Message + " on part, removing part from highlight list");
                        hp.highlightParts.Remove(part);
                    }
                }
                hp.partsHighlighted = false;
            }
        }
    }
}
