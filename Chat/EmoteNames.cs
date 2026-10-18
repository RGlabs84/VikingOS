using System.Text.RegularExpressions;

namespace BarrkUI.ChatOverhaul
{
    // WHAT A SHORTCODE NAME LOOKS LIKE, in one place.
    //
    // The renderer (which turns ":joy:" into a picture), the picker's autocomplete strip and its type-it-in-full completion each used to
    // carry their own copy of "letters, digits, underscore, hyphen, two to twenty-four of them". Three copies of one rule is how 42 of
    // gemoji's own names went untypeable without anyone deciding so: `:+1:` has a plus in it, `:x:` and `:o:` are one letter, and the
    // long ones (`:hand_with_index_finger_and_thumb_crossed:` is forty characters) were longer than twenty-four. The pictures were all
    // embedded; the rule said no.
    //
    // THE RULE NOW. A name is 1 to 48 characters of letters, digits, '_', '-' and '+'. Forty-eight is the longest gemoji name (forty)
    // with room to grow; the cap exists so the regex and the autocomplete do bounded work on any text a player or a server can send.
    //
    // ONE LETTER IS A SHORTCODE ONLY WHEN IT IS CLOSED. ":x:" is the cross mark, but ":x" is also a face people type on purpose, and so
    // are ":o" and ":v". The type-it-in-full completion (":smile hi" becomes ":smile: hi") therefore asks for two characters or more, so
    // an emoticon stays the emoticon it was typed as; the renderer, which only sees names the player closed themselves, takes one.
    internal static class EmoteNames
    {
        public const int MaxLength = 48;

        // Inside a character class: '+' needs no escape, '-' is escaped so it stays a literal wherever the class is spliced.
        private const string NameChars = "A-Za-z0-9_+\\-";

        public static bool IsNameChar(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '+';
        }

        // ":name:" with both colons - group 1 is the name.
        public static readonly Regex Closed = new Regex(":([" + NameChars + "]{1,48}):", RegexOptions.Compiled);

        // ":name" with no closing colon, followed by anything that is neither a name character nor another colon. The lookahead is what
        // keeps an already-closed ":smile:" untouched: its name is followed by ':'. Two characters or more - see the header.
        public static readonly Regex Open = new Regex(":([" + NameChars + "]{2,48})(?![" + NameChars + ":])", RegexOptions.Compiled);

        // Every character is a name character and the length is in range. `minLength` is 1 for a closed token and 2 for completing one.
        public static bool IsName(string text, int minLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length < minLength || text.Length > MaxLength) return false;

            foreach (char c in text)
            {
                if (!IsNameChar(c)) return false;
            }
            return true;
        }
    }
}
