using UnityEngine;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private void EnsureGuiResources()
        {
            if (windowStyle != null)
            {
                return;
            }

            panelTexture = MakeTexture(new Color(0.08f, 0.09f, 0.11f, 0.92f));
            rowTexture = MakeTexture(new Color(0.16f, 0.17f, 0.2f, 0.92f));
            ownerTexture = MakeTexture(new Color(0.24f, 0.31f, 0.45f, 0.95f));
            voteTexture = MakeTexture(new Color(0.10f, 0.48f, 0.43f, 0.98f));
            fallbackAvatar = MakeTexture(new Color(0.24f, 0.25f, 0.28f, 1f));

            windowStyle = new GUIStyle(GUI.skin.window);
            entryStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            windowStyle.normal.background = panelTexture;
            windowStyle.onNormal.background = panelTexture;
            windowStyle.fontSize = 18;
            windowStyle.padding = new RectOffset(12, 12, 30, 12);
            boxStyle = new GUIStyle(GUI.skin.box);
            boxStyle.normal.background = panelTexture;

            subTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f, 1f) }
            };
            playerNameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                clipping = TextClipping.Clip,
                normal = { textColor = Color.white }
            };
            mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                normal = { textColor = new Color(0.72f, 0.75f, 0.8f, 1f) }
            };
            badgeStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                normal = { textColor = new Color(0.88f, 0.92f, 1f, 1f) }
            };
            voteBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
        }

        private void OnDestroy()
        {
            CloseParty();
            Destroy(panelTexture);
            Destroy(rowTexture);
            Destroy(ownerTexture);
            Destroy(voteTexture);
            Destroy(fallbackAvatar);
        }

        private static Texture2D MakeTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
