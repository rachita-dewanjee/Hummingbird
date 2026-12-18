using System.Collections.Generic;
using UnityEngine.InputSystem;

/// <summary>
/// Keyboard input used by the human-controlled hummingbird.
/// A key counts as pressed when it is pressed on the real keyboard or when the
/// demo recorder (Hummingbird > Record Demo Video, Editor only) holds it.
/// In normal play nothing is ever held, so this is the same as reading the keyboard.
/// </summary>
public static class DemoInput
{
    private static readonly HashSet<Key> held = new HashSet<Key>();

    public static void Hold(params Key[] keys) { foreach (var k in keys) held.Add(k); }
    public static void Release(params Key[] keys) { foreach (var k in keys) held.Remove(k); }
    public static void ReleaseAll() => held.Clear();

    public static bool IsPressed(Keyboard keyboard, Key key)
    {
        return held.Contains(key) || (keyboard != null && keyboard[key].isPressed);
    }
}
