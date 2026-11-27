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
            voteTexture = MakeTexture(new Color(0.16f, 0.62f, 0.29f, 0.95f));
            fallbackAvatar = MakeTexture(new Color(0.24f, 0.25f, 0.28f, 1f));

            windowStyle = new GUIStyle(GUI.skin.window);
            windowStyle.normal.background = panelTexture;
            boxStyle = new GUIStyle(GUI.skin.box);
            boxStyle.normal.background = panelTexture;

            subTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f, 1f) }
            };
            playerNameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                clipping = TextClipping.Clip,
                normal = { textColor = Color.white }
            };
            mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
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
