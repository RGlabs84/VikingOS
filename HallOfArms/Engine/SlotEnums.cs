namespace BarrkUI.HallOfArms
{
    // Pure (no game types), so the offline harness can compile SlotMap with it.
    internal enum SlotKind
    {
        Gear,   // holds one equipped item; an item in a gear cell is always equipped (ArmsEngine.Reconcile keeps it so)
        Holder, // holds only its own items (a spellbook, arrows), and nothing is equipped by being there
        Quick   // holds anything; nothing is equipped by being there
    }

    // Where a slot sits on the body. The panel's presets place sockets by this; the engine does not care.
    internal enum Anatomy
    {
        Head, Neck, Chest, Legs, Back, Belt, Finger, Trinket, Pack, Quiver, Satchel, Pouch
    }
}
