using KSP.Localization;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using ToolbarControl_NS;
using ClickThroughFix;
using KSP_Log;

namespace KSPColorPicker
{

    // Based on the following:  https://gist.github.com/boj/1181465

    /// <summary>
    /// This mod provides a simple ColorPicker for a mod.  It doesn't do anything by 
    /// itself, it is a tool to be used by another mod.

    /// This was originally written for use in the OSE Workshop, and is use by
    /// both OSE Workshop and the PWB Fuel Balander mods
    /// 
    /// Note that there is a Unity class called ColorPicker.In order to differentiate
    /// this mod, it's called KSP_ColorPicker
    /// </summary>
    public class KSP_ColorPicker : MonoBehaviour
    {
        // Public fields

        public static KSP_ColorPicker colorPickerInstance = null;
        public static bool showPicker { get; private set; } = false;
        public static bool success { get; private set; } = false;

        // the color that has been chosen
        private static Color selectedColor;
        public static Color SelectedColor { get { return selectedColor; } }


        // Private and internal fields

        #region NO_LOCALIZATION
        // The log title is also the name of the log file, so it must not be translated
        private static Log Log = new Log("ColorPicker");
        #endregion

        internal bool destroyOnClose = false;
        internal bool useDefinedPosition = false;
        internal int positionLeft = 0;
        internal int positionTop = 0;

        // the solid texture which everything is compared against
        internal Texture2D colorPicker;

        // the picker being displayed
        private Texture2D displayPicker;


        private Color lastSetColor;

        internal bool useDefinedSize = false;
        internal int textureWidth = 400;
        internal int textureHeight = 400;

        private float saturationSlider = 0.0F;
        private Texture2D saturationTexture;
        private Texture2D styleTexture;

        private bool activePingsNeeded = true;

        private Rect _windowPos;
        private GUIStyle saturationTextureStyle;
        private GUIStyle styleTextureStyle;
        // Full path of the texture without extension; null means: use the texture the user selected last time
        private string texturePath = null;
        #region NO_LOCALIZATION
        private static string TEXTURES { get { return SpaceTuxUtility.AppRootPath.Path + "/GameData/SpaceTuxLibrary/PluginData/Images"; } }

        /// <summary>
        /// Full path (without extension) of a texture in the TEXTURES directory
        /// </summary>
        private static string TexturePath(string name)
        {
            return TEXTURES + "/" + name.TrimStart('/', '\\');
        }

        /// <summary>
        /// Makes two texture paths comparable: same directory separator, no .png extension, case ignored by the caller
        /// </summary>
        private static string NormalizePath(string path)
        {
            string p = path.Replace('\\', '/');
            if (p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                p = p.Substring(0, p.Length - 4);
            return p;
        }
        #endregion
        double lastTimePinged = 0;

        Settings settings = new Settings();

        public void PingTime()
        {
            lastTimePinged = Time.realtimeSinceStartup;
        }

        public static string[] AvailableTextures()
        {
            #region NO_LOCALIZATION
            string[] png = Directory.GetFiles(TEXTURES, "*.png");
            #endregion

            // Names without directory and extension; pass one as texturePath to CreateColorPicker
            return png.Select(x => Path.GetFileNameWithoutExtension(x)).OrderBy(x => x).ToArray();
        }

        /// <summary>
        /// Create a Color Picker process with initialColor, texturePath and activePingsNeeded
        /// </summary>
        /// <param name="initialColor">Sets the initial color</param>
        /// <param name="texturePath">Path to a ColorPicker texture</param>
        /// <param name="activePingsNeeded"></param>
        /// <returns>KSP_ColorPicker</returns>
        public static KSP_ColorPicker CreateColorPicker(Color initialColor, string texturePath, bool activePingsNeeded = true)
        { return CreateColorPicker(initialColor, false, texturePath, 0, 0, activePingsNeeded, true); }

        /// <summary>
        /// Create a Color Picker process with initialColor, texturePath and activePingsNeeded, and destroyOnClose
        /// </summary>
        /// <param name="initialColor">Sets the initial color</param>
        /// <param name="texturePath">Path to a ColorPicker texture</param>
        /// <param name="activePingsNeeded">If true, window needs frequent "pings" to not automatically close</param>
        /// <param name="destroyOnClose">If true, then destroys the window when closed</param>
        /// <returns>KSP_ColorPicker</returns>
        /// 
        public static KSP_ColorPicker CreateColorPicker(Color initialColor, string texturePath = null, bool activePingsNeeded = true, bool destroyOnClose = true)
        { return CreateColorPicker(initialColor, false, texturePath, 0, 0, activePingsNeeded, destroyOnClose); }

        /// <summary>
        /// Create a Color Picker process with initialColor, useDefinedPosition, texturePath pLeft, pTop, activePingsNeeded,  destroyOnClose
        /// </summary>
        /// <param name="initialColor">Sets the initial color</param>
        /// <param name="useDefinedPosition">Indicates whether a user-defined position is specified </param>
        /// <param name="texturePath">Path to a ColorPicker texture</param>
        /// <param name="pLeft">Left most pixel position of the window</param>
        /// <param name="pTop">Top most pixel position of the window</param>
        /// <param name="activePingsNeeded">If true, window needs frequent "pings" to not automatically close</param>
        /// <param name="destroyOnClose">If true, then destroys the window when closed</param>
        /// <returns>KSP_ColorPicker</returns>
        public static KSP_ColorPicker CreateColorPicker(Color initialColor, bool useDefinedPosition = false, string texturePath = null,
            int pLeft = 0, int pTop = 0, bool activePingsNeeded = true, bool destroyOnClose = true)
        {
            GameObject go = new GameObject();
            colorPickerInstance = go.AddComponent<KSP_ColorPicker>();
            colorPickerInstance.useDefinedPosition = useDefinedPosition;
            colorPickerInstance.positionLeft = pLeft;
            colorPickerInstance.positionTop = pTop;
            colorPickerInstance.activePingsNeeded = activePingsNeeded;
            // Without pings the picker would close in the first OnGUI; start the clock now
            colorPickerInstance.lastTimePinged = Time.realtimeSinceStartup;

            pickerTextures = AvailableTextures();

            // If it's not a rooted path, then assume it's in the TEXTURES directory
            if (!string.IsNullOrEmpty(texturePath))
                colorPickerInstance.texturePath = System.IO.Path.IsPathRooted(texturePath) ? texturePath : TexturePath(texturePath);

            colorPickerInstance.destroyOnClose = destroyOnClose;
            colorPickerInstance.lastSetColor = initialColor;
            showPicker = true;
            success = false;
            colorPickerInstance.FindInitTexture();
            colorPickerInstance.LoadAndInitTexture();
            return colorPickerInstance;
        }

        /// <summary>
        /// If true, uses the standard KSP skin
        /// </summary>
        public bool UseKSPskin { private get; set; } = true;
        static string[] pickerTextures;

        int? curTextureNum = null;

        /// <summary>
        /// If the caller did not specify a texture, use the one the user selected last time (or the first one)
        /// </summary>
        void FindInitTexture()
        {
            if (texturePath != null || pickerTextures.Length == 0)
                return;
            int selected = settings != null ? settings.selectedColorPicker : 0;
            if (selected < 0 || selected >= pickerTextures.Length)
                selected = 0;
            texturePath = TexturePath(pickerTextures[selected]);
        }

        void LoadAndInitTexture()
        {
            colorPicker = new Texture2D(2, 2);
            bool rc = texturePath != null && ToolbarControl.LoadImageFromFile(ref colorPicker, texturePath);
            curTextureNum = null;
            if (texturePath != null)
            {
                string wanted = NormalizePath(texturePath);
                for (int i = 0; i < pickerTextures.Length; i++)
                {
                    if (string.Equals(NormalizePath(TexturePath(pickerTextures[i])), wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        curTextureNum = i;
                        break;
                    }
                }
            }
            if (!rc)
            {
                Log.Error("Unable to load ColorPicker image: " + texturePath);
                CloseAndDestroy();
                return;
            }
            colorPicker.Apply();
            displayPicker = colorPicker;
#if false
            if (!useDefinedSize)
            {
                textureWidth = Math.Min(400, colorPicker.width);
                textureHeight = Math.Min(400, colorPicker.height);
            }
#endif
            if (windowInitialized)
            {
                // Reloading after a texture change: keep the window where the user put it
                positionLeft = (int)_windowPos.x;
                positionTop = (int)_windowPos.y;
            }
            else if (!useDefinedPosition)
            {
                positionLeft = (Screen.width / 2) - (textureWidth / 2);
                positionTop = (Screen.height / 2) - (textureHeight / 2);
            }
            windowInitialized = true;
            saturationTexture = new Texture2D(20, textureHeight);
            SetSaturationTexture(Color.black);

            saturationTextureStyle = new GUIStyle();
            saturationTextureStyle.stretchHeight = true;
            saturationTextureStyle.stretchWidth = true;

            selectedColor = lastSetColor;
            // small color picker box texture
            styleTexture = new Texture2D(1, 1);
            styleTexture.SetPixel(0, 0, selectedColor);
            _windowPos = new Rect(positionLeft, positionTop, textureWidth + 70, textureHeight + 70 + TITLE_HEIGHT);

            styleTextureStyle = new GUIStyle();
        }


        void SetSaturationTexture(Color c)
        {
            for (int j = 0; j < textureHeight; j++)
            {
                float v = ((float)(j + 1) / (float)textureHeight * 2.0f) - 1f;
                Color newColor = c + new Color(v, v, v, 1);

                for (int i = 0; i < saturationTexture.width; i++)
                    saturationTexture.SetPixel(i, j, newColor);
            }
            saturationTexture.Apply();
        }

        bool reloadTexture = false;
        bool windowInitialized = false;
        void OnGUI()
        {
            if (UseKSPskin)
                GUI.skin = HighLogic.Skin;

            if (activePingsNeeded && Time.realtimeSinceStartup - lastTimePinged > 0.25f)
                CloseAndDestroy();

            if (!showPicker) return;
            if (reloadTexture)
            {
                reloadTexture = false;
                LoadAndInitTexture();
                // Remember the texture the user picked with the < and > buttons
                if (settings != null && curTextureNum != null)
                    settings.Save((int)curTextureNum);
                if (!showPicker) return;
            }
            _windowPos = ClickThruBlocker.GUIWindow(3456789, _windowPos, DrawWindowContents, Localizer.Format("#LOC_SpaceTuxLib_9"));
        }


        const int BOTTOM_RIGHT_MARGIN = 60;
        const int BUTTON_HEIGHT = 25;
        const int BUTTON_WIDTH = 60;
        const int ARROW_WIDTH = 30;
        const int TITLE_HEIGHT = 25;
        void DrawWindowContents(int id)
        {
            GUI.Box(new Rect(3, TITLE_HEIGHT + 3, textureWidth + BOTTOM_RIGHT_MARGIN, textureHeight + BOTTOM_RIGHT_MARGIN), "");

            if (GUI.RepeatButton(new Rect(6, TITLE_HEIGHT + 6, textureWidth + 10, textureHeight + 10), displayPicker, GUIStyle.none))
            {
                int a = (int)Input.mousePosition.x - (int)_windowPos.x;
                int b = textureHeight - (int)((Screen.height - Input.mousePosition.y) - (int)_windowPos.y);

                selectedColor = displayPicker.GetPixel(a, b);

                lastSetColor = selectedColor;
            }

            saturationSlider = GUI.VerticalSlider(new Rect(textureWidth + 13, TITLE_HEIGHT + 6, 10, textureHeight), saturationSlider, 1, -1);
            SetSaturationTexture(lastSetColor);
            selectedColor = lastSetColor + new Color(saturationSlider, saturationSlider, saturationSlider);


            GUI.Box(new Rect(textureWidth + 30, TITLE_HEIGHT + 6, 20, textureHeight), saturationTexture, saturationTextureStyle);

            // Bottom row, left to right: < > | Accept Cancel | "Selected Color -->" | color box
            float rowY = TITLE_HEIGHT + textureHeight + (BOTTOM_RIGHT_MARGIN - BUTTON_HEIGHT) / 2;

            if (curTextureNum != null)
            {
                if (GUI.Button(new Rect(10, rowY, ARROW_WIDTH, BUTTON_HEIGHT), "<"))
                {
                    curTextureNum--;
                    if (curTextureNum < 0)
                        curTextureNum = pickerTextures.Length - 1;
                    texturePath = TexturePath(pickerTextures[(int)curTextureNum]);
                    reloadTexture = true;
                }
                if (GUI.Button(new Rect(15 + ARROW_WIDTH, rowY, ARROW_WIDTH, BUTTON_HEIGHT), ">"))
                {
                    curTextureNum++;
                    if (curTextureNum >= pickerTextures.Length)
                        curTextureNum = 0;
                    texturePath = TexturePath(pickerTextures[(int)curTextureNum]);
                    reloadTexture = true;
                }
            }

            if (GUI.Button(new Rect(10 + textureWidth / 2 - BUTTON_WIDTH, rowY, BUTTON_WIDTH, BUTTON_HEIGHT), Localizer.Format("#LOC_SpaceTuxLib_11")))
            {
                selectedColor = styleTexture.GetPixel(0, 0);
                success = true;
                CloseAndDestroy();
            }
            if (GUI.Button(new Rect(15 + textureWidth / 2, rowY, BUTTON_WIDTH, BUTTON_HEIGHT), Localizer.Format("#LOC_SpaceTuxLib_10")))
            {
                success = false;
                CloseAndDestroy();
            }

            GUI.Label(new Rect(textureWidth - BUTTON_WIDTH * 2, rowY, BUTTON_WIDTH * 2, BUTTON_HEIGHT), Localizer.Format("#LOC_SpaceTuxLib_12"));

            // color display

            styleTexture.SetPixel(0, 0, selectedColor);
            styleTexture.Apply();

            styleTextureStyle.normal.background = styleTexture;
            GUI.Box(new Rect(textureWidth + 10, TITLE_HEIGHT + textureHeight + 10, 30, 30), new GUIContent(""), styleTextureStyle);

            GUI.DragWindow();
        }

        void CloseAndDestroy()
        {
            // hide picker
            showPicker = false;

            if (destroyOnClose)
            {
                if (colorPickerInstance == this)
                    colorPickerInstance = null;
                // The GameObject was created only for this picker
                Destroy(gameObject);
            }
        }
    }
}
