using System;
using System.Runtime.InteropServices;

namespace LyricRide
{
    public enum Hotkey { None, Toggle, Style, Palette, World, Later, Earlier }

    // Read through Windows so it works whichever input system the game uses.
    public class Hotkeys
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        const int Ctrl = 0x11;
        static readonly int[] Keys = { 'L', 'K', 'J', 'O', 0x25, 0x27 };
        static readonly Hotkey[] Actions = { Hotkey.Toggle, Hotkey.Style, Hotkey.Palette, Hotkey.World, Hotkey.Later, Hotkey.Earlier };
        readonly bool[] held = new bool[Keys.Length];

        public Hotkey Read()
        {
            var result = Hotkey.None;
            bool ctrl = Down(Ctrl) && GameFocused();
            for (int i = 0; i < Keys.Length; i++)
            {
                bool down = ctrl && Down(Keys[i]);
                if (down && !held[i]) result = Actions[i];
                held[i] = down;
            }
            return result;
        }

        static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

        static bool GameFocused()
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out var process);
            return process == (uint)Environment.ProcessId;
        }
    }
}
