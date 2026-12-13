// GameMaker virtual-key adapter for IC scripts, using Unity's Input System.
using UnityEngine.InputSystem;
namespace VisionStarchasers
{
    public static class IcKeyMap
    {
        public static bool TryMap(int code,out Key key,out Key alternate)
        {
            alternate=Key.None;key=Key.None;
            if(code>=65 && code<=90)key=Key.A+code-65;
            else if(code>=48 && code<=57)key=code==48?Key.Digit0:Key.Digit1+code-49;
            else if(code>=96 && code<=105)key=Key.Numpad0+code-96;
            else if(code>=112 && code<=123)key=Key.F1+code-112;
            else switch(code)
            {
                case 8:key=Key.Backspace;break;case 9:key=Key.Tab;break;
                case 13:key=Key.Enter;alternate=Key.NumpadEnter;break;
                case 16:key=Key.LeftShift;alternate=Key.RightShift;break;
                case 17:key=Key.LeftCtrl;alternate=Key.RightCtrl;break;
                case 18:key=Key.LeftAlt;alternate=Key.RightAlt;break;
                case 19:key=Key.Pause;break;case 20:key=Key.CapsLock;break;
                case 27:key=Key.Escape;break;case 32:key=Key.Space;break;
                case 33:key=Key.PageUp;break;case 34:key=Key.PageDown;break;case 35:key=Key.End;break;case 36:key=Key.Home;break;
                case 37:key=Key.LeftArrow;break;case 38:key=Key.UpArrow;break;case 39:key=Key.RightArrow;break;case 40:key=Key.DownArrow;break;
                case 45:key=Key.Insert;break;case 46:key=Key.Delete;break;
                case 106:key=Key.NumpadMultiply;break;case 107:key=Key.NumpadPlus;break;case 109:key=Key.NumpadMinus;break;
                case 110:key=Key.NumpadPeriod;break;case 111:key=Key.NumpadDivide;break;
                case 186:key=Key.Semicolon;break;case 187:key=Key.Equals;break;case 188:key=Key.Comma;break;
                case 189:key=Key.Minus;break;case 190:key=Key.Period;break;case 191:key=Key.Slash;break;case 192:key=Key.Backquote;break;
                case 219:key=Key.LeftBracket;break;case 220:key=Key.Backslash;break;case 221:key=Key.RightBracket;break;case 222:key=Key.Quote;break;
            }
            return key!=Key.None;
        }
    }
}
