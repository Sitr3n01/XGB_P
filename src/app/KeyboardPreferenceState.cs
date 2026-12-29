// Preferencias do teclado virtual, gravadas em keyboard.json.
using System.Runtime.Serialization;

namespace XGBP.Design
{
    [DataContract]
    sealed class KeyboardPreferenceState
    {
        [DataMember(IsRequired = true)] public int Version = 1;
        [DataMember(IsRequired = true)] public bool AutoOpen = true;
        [DataMember(IsRequired = true)] public bool KeySounds = true;
        [DataMember(IsRequired = true)] public string Position = "auto";
        // Ausente nos arquivos antigos: vale ligado (ADR 0125).
        [DataMember] public bool CloseWindowsInGames = true;
        [OnDeserializing] void Defaults(StreamingContext context) { CloseWindowsInGames = true; }
        public KeyboardPreferenceState Copy()
        { return new KeyboardPreferenceState { AutoOpen = AutoOpen, KeySounds = KeySounds, Position = Position, CloseWindowsInGames = CloseWindowsInGames }; }
    }
}
