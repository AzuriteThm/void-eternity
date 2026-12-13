using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InfinityCreatingPlayer
{
    // Physical input only; IME text never enters the judgement path.
    public static class PlayerInput
    {
        static Key KeyOf(KeyCode key)
        {
            string name=key.ToString();
            if(name.StartsWith("Alpha",StringComparison.Ordinal))name="Digit"+name.Substring(5);
            if(name=="Return")name="Enter";if(name=="KeypadEnter")name="NumpadEnter";
            if(name=="LeftControl")name="LeftCtrl";if(name=="RightControl")name="RightCtrl";
            return Enum.TryParse<Key>(name,true,out var result)?result:Key.None;
        }
        public static bool GetKey(KeyCode key){var k=KeyOf(key);return k!=Key.None&&Keyboard.current!=null&&Keyboard.current[k].isPressed;}
        public static bool GetKeyDown(KeyCode key){var k=KeyOf(key);return k!=Key.None&&Keyboard.current!=null&&Keyboard.current[k].wasPressedThisFrame;}
        public static bool GetKeyUp(KeyCode key){var k=KeyOf(key);return k!=Key.None&&Keyboard.current!=null&&Keyboard.current[k].wasReleasedThisFrame;}
        static UnityEngine.InputSystem.Controls.ButtonControl MouseButton(int button)=>Mouse.current==null?null:button==0?Mouse.current.leftButton:button==1?Mouse.current.rightButton:Mouse.current.middleButton;
        public static bool GetMouseButton(int button)=>MouseButton(button)?.isPressed??false;
        public static bool GetMouseButtonDown(int button)=>MouseButton(button)?.wasPressedThisFrame??false;
        public static bool GetMouseButtonUp(int button)=>MouseButton(button)?.wasReleasedThisFrame??false;
        public static Vector2 mouseScrollDelta=>Mouse.current==null?Vector2.zero:Mouse.current.scroll.ReadValue()/120;
        public static Vector3 mousePosition=>Mouse.current==null?Vector3.zero:(Vector3)Mouse.current.position.ReadValue();
    }
}
