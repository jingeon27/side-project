using System;
using System.Collections.Generic;
using UnityEngine;

namespace EarthB.Viewer
{
    internal sealed class MapTexture : IDisposable
    {
        private readonly Landscape grid = new Landscape();
        private Texture2D texture;
        private MapFrame previous;
        private int pinned = -1, target;
        private bool masked, centered;

        public void Draw(Rect rect, MapFrame frame, int size, int person, int selected, bool personal,
            IReadOnlyList<int> path, bool center)
        {
            if (frame != previous || person != pinned || target != selected || personal != masked || centered != center)
            {
                grid.Render(frame, size, person, selected, personal, path, center);
                if (texture == null || texture.width != grid.Side)
                {
                    Dispose();
                    texture = new Texture2D(grid.Side, grid.Side, TextureFormat.RGBA32, false)
                        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                }
                texture.LoadRawTextureData(grid.Pixels);
                texture.Apply(false);
                previous = frame;
                pinned = person;
                target = selected;
                masked = personal;
                centered = center;
            }
            GUI.DrawTexture(rect, texture);
        }

        public int CellAt(Rect rect, Vector2 point, int size)
        {
            if (texture == null || grid.Side != size * 16) return -1;
            return grid.CellAt((int)((point.x - rect.x) * size / rect.width), (int)((point.y - rect.y) * size / rect.height));
        }

        public void Dispose()
        {
            if (texture != null) UnityEngine.Object.Destroy(texture);
        }
    }
}
