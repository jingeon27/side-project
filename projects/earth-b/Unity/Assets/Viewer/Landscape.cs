#nullable disable
using System;
using System.Collections.Generic;

namespace EarthB.Viewer
{
    // Software pixel art. Rebuild once per new frame/selection, not once per IMGUI event.
    public sealed class Landscape
    {
        private const int Unit = 16;
        private static readonly int[] Shirts = { 0x516985, 0x6b5473, 0xf8e0a2, 0x477b83, 0xf2ba68, 0xada29b };
        private static readonly int[] Hair = { 0x443637, 0x664138, 0x392d2d, 0x7a442b };
        private static readonly int[] Skin = { 0xffcf99, 0xf6b482, 0xc9815c, 0xffdba1 };
        public int Side { get; private set; }
        public byte[] Pixels { get; private set; }
        private bool[] visible;
        private int size;
        private int follow = -1;

        private void Rect(int left, int top, int width, int height, int rgb)
        {
            for (var row = Math.Max(0, top); row < Math.Min(Side, top + height); row++)
            {
                var offset = ((Side - row - 1) * Side + Math.Max(0, left)) * 4;
                for (var col = Math.Max(0, left); col < Math.Min(Side, left + width); col++)
                {
                    Pixels[offset++] = (byte)(rgb >> 16);
                    Pixels[offset++] = (byte)(rgb >> 8);
                    Pixels[offset++] = (byte)rgb;
                    Pixels[offset++] = 255;
                }
            }
        }

        private void Border(int x, int y, int edge, int color)
        {
            Rect(x, y, edge, 1, color);
            Rect(x, y + edge - 1, edge, 1, color);
            Rect(x, y, 1, edge, color);
            Rect(x + edge - 1, y, 1, edge, color);
        }

        private int Wrapped(int delta) => (delta + size + size / 2) % size - size / 2;
        private int Axis(int value, int center) => follow < 0 ? value : Wrapped(value - center) + size / 2;

        private int X(int id) => Unit * Axis(id % size, follow % size);
        private int Y(int id) => Unit * Axis(id / size, follow / size);

        public int CellAt(int col, int row)
        {
            if (follow < 0) return row * size + col;
            return (row + follow / size + size / 2) % size * size + (col + follow % size + size / 2) % size;
        }

        public void Render(MapFrame frame, int side, int tracked, int selectedCell, bool personal,
            IReadOnlyList<int> path, bool center = false)
        {
            size = side;
            var location = frame.people[tracked].cell;
            follow = center ? location : -1;
            if (Side != side * Unit)
            {
                Side = side * Unit;
                Pixels = new byte[Side * Side * 4];
                visible = new bool[side * side];
            }
            for (var i = 0; i < visible.Length; i++)
            {
                var distance = Math.Abs(Wrapped(i % size - location % size)) + Math.Abs(Wrapped(i / size - location / size));
                visible[i] = !personal || distance <= 2;
                var x = X(i);
                var y = Y(i);
                if (!visible[i]) Rect(x, y, 16, 16, 0x223238);
                else
                {
                    Rect(x, y, 16, 16, i * 13 % 7 < 4 ? 0xc99e65 : 0xc29960);
                    var speck = x + 2 + i * 7 % 10;
                    var line = y + 2 + i * 5 % 11;
                    Rect(speck, line, 3, 1, 0xab804c);
                    Rect(x + 1 + i * 3 % 8, y + 1 + i * 7 % 12, 2, 1, 0xddb978);
                    if (i % 11 == 0)
                    {
                        Rect(speck, line - 1, 2, 2, 0xad8250);
                        Rect(speck + 1, line - 2, 2, 1, 0xe5bd77);
                    }
                }
            }
            foreach (var i in frame.wet)
            {
                if (!visible[i]) continue;
                var x = X(i);
                var y = Y(i);
                Rect(x, y, 16, 16, i % 5 < 2 ? 0x46786c : 0x447165);
                var edge = x + 2 + (i * 3) % 5;
                var row = y + 6 + (i * 5) % 8;
                Rect(edge, row, 6, 1, 0x6eaa94);
                Rect(edge + 4, row - 2, 4, 1, 0x6eaa94);
            }
            if (path != null && !personal)
            {
                foreach (var i in path) Rect(X(i) + 6, Y(i) + 6, 4, 4, 0xfde7a3);
            }
            foreach (var tile in frame.cells)
            {
                if (!visible[tile.cell]) continue;
                var x = X(tile.cell);
                var y = Y(tile.cell);
                if (tile.stage == 1)
                {
                    Rect(x + 2, y + 10, 6, 4, 0x785337);
                    Rect(x + 3, y + 9, 4, 4, 0xffec99);
                    Rect(x + 4, y + 9, 2, 1, 0xfffbe6);
                }
                else
                {
                    Rect(x + 4, y + 6, 2, 8, 0x2d4e31);
                    Rect(x + 1, y + 7, 4, 3, 0x94d674);
                    Rect(x + 5, y + 5, 4, 3, 0xb3e778);
                    if (tile.stage == 3)
                        for (var n = 0; n < tile.count; n++)
                        {
                            var top = n == 1 ? y + 1 : y + 3;
                            Rect(x + 1 + n * 3, top, 3, 5, 0x875421);
                            Rect(x + 1 + n * 3, top, 2, 4, 0xffdd57);
                        }
                }
            }
            foreach (var p in frame.people)
            {
                if (p.id != tracked && !personal) Villager(p, false);
            }
            Villager(frame.people[tracked], true);
            var head = X(location) + 10;
            var markerTop = Y(location);
            if (markerTop >= 9)
            {
                Rect(head - 4, markerTop - 9, 9, 3, 0x462f2a);
                Rect(head - 3, markerTop - 6, 7, 2, 0x462f2a);
                Rect(head - 2, markerTop - 4, 5, 2, 0x462f2a);
                Rect(head - 3, markerTop - 8, 7, 2, 0xffefad);
                Rect(head - 2, markerTop - 6, 5, 1, 0xffefad);
                Rect(head - 1, markerTop - 5, 3, 1, 0xffefad);
            }
            if (selectedCell >= 0 && visible[selectedCell] && !personal)
            {
                var x = X(selectedCell);
                var y = Y(selectedCell);
                Border(x, y, 16, 0x163941);
                Border(x + 1, y + 1, 14, 0xb0f5ff);
            }
        }

        private void Villager(Person p, bool tracked)
        {
            var x = X(p.cell);
            var y = Y(p.cell);
            if (tracked) Border(x, y, 16, 0xfff6bd);
            Rect(x + 6, y + 12, 9, 2, 0x614f3f);
            Rect(x + 8, y + 8, 2, 5, 0x393338);
            Rect(x + 12, y + 8, 2, 5, 0x393338);
            Rect(x + 7, y + 7, 8, 4, tracked ? 0xff6b42 : Shirts[p.id % Shirts.Length]);
            Rect(x + 8, y + 3, 6, 5, Skin[p.id / 4 % Skin.Length]);
            Rect(x + 7, y + 2, 7, 3, Hair[p.id / 7 % Hair.Length]);
            Rect(x + 12, y + 5, 1, 2, 0x392f30);
            Rect(x + 9, y + 5, 1, 2, 0x392f30);
            if (p.id % 5 == 1)
            {
                Rect(x + 8, y + 1, 6, 2, 0xebbb64);
                Rect(x + 6, y + 3, 10, 1, 0xffdf91);
            }
            if (p.satiety == 0) Rect(x + 8, y + 14, 6, 1, 0xe1362b);
        }
    }
}
