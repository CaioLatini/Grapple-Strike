using UnityEngine;

namespace GrappleStrike
{
    /// <summary>One frame of player intent. Produced by the keyboard/mouse for humans, by BotBrain for bots and by AutoTest.</summary>
    public struct InputFrame
    {
        public Vector2 move;
        public bool jump, jumpPressed, crouch, walk, hook;
        public bool fire, firePressed, alt, altPressed, reload;
        /// <summary>V: switches the fire mode of weapons that have one (M60: automatic / burst of 3).</summary>
        public bool fireMode;
        /// <summary>1..3 to select a weapon slot, 0 = no change.</summary>
        public int slot;
        /// <summary>-1 / +1 mouse wheel step, 0 = none.</summary>
        public int wheel;
        public float yawDelta, pitchDelta;
        /// <summary>-1 = lean left, +1 = lean right.</summary>
        public float lean;
    }
}
