using UnityEngine;

namespace EasyCraft
{
    public enum PlayerActionType
    {
        Swing,
        DigHit,
        Break,
        Place,
        Eat,
        Hurt,
        Jump,
        Step,
        Equip,
        MenuOpen,
        MenuClose,
        FoodBite,
    }

    public readonly struct PlayerAction
    {
        public readonly PlayerActionType Type;
        public readonly Vector3 Position;
        public readonly string Block;
        public readonly string Item;

        public PlayerAction(
            PlayerActionType type,
            Vector3 position,
            string block = null,
            string item = null
        )
        {
            Type = type;
            Position = position;
            Block = block;
            Item = item;
        }
    }
}
