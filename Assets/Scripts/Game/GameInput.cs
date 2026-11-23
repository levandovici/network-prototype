using System;
using UnityEngine.InputSystem;

namespace NetProto.Game
{
    /// <summary>
    /// Gameplay controls built on the new Input System, declared in code so the
    /// feature set lives next to the character that consumes it.
    /// </summary>
    public sealed class GameInput : IDisposable
    {
        readonly InputActionMap _map;

        public InputAction Move { get; }
        public InputAction Look { get; }
        public InputAction Jump { get; }
        public InputAction Interact { get; }
        public InputAction Throw { get; }
        public InputAction Delete { get; }
        public InputAction SpawnItem { get; }
        public InputAction CycleColor { get; }
        public InputAction Pause { get; }

        public GameInput()
        {
            _map = new InputActionMap("Game");

            Move = _map.AddAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            Look = _map.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            Jump = _map.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            Interact = _map.AddAction("Interact", InputActionType.Button, "<Keyboard>/e");
            Throw = _map.AddAction("Throw", InputActionType.Button, "<Mouse>/leftButton");
            Delete = _map.AddAction("Delete", InputActionType.Button, "<Keyboard>/x");
            SpawnItem = _map.AddAction("SpawnItem", InputActionType.Button, "<Keyboard>/f");
            CycleColor = _map.AddAction("CycleColor", InputActionType.Button, "<Keyboard>/c");
            Pause = _map.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
        }

        public void Enable() => _map.Enable();
        public void Disable() => _map.Disable();

        public void Dispose()
        {
            _map.Disable();
            _map.Dispose();
        }
    }
}
