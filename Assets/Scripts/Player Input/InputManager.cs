using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlameFighter.Input
{
    [RequireComponent(typeof(SerialReceive))]
    public class InputManager : MonoBehaviour
    {
        public static InputManager Instance;
        // private static InputManager outstance;
        // public static InputManager Instance
        // {
        //     get
        //     {
        //         if (outstance == null)
        //         {
        //             outstance = FindFirstObjectByType<InputManager>();
        //             if (outstance == null)
        //             {
        //                 var go = new GameObject("InputManager");
        //                 outstance = go.AddComponent<InputManager>();
        //             }
        //         }
        //         return outstance;
        //     }
        //     private set => outstance = value;
        // }

        private PlayerInputs PIA;
        private SerialReceive serial;

        [Header("Move Inputs")]
        public bool UseFixedInputs;
        public Vector3 RawInput;
        public Vector2 MoveInput;
        public Vector2 WalkInput;

        public event Action OnMove, OffMove, OnWalk, OffWalk, OnConfirm, OnChange;
        private Action<InputAction.CallbackContext> onMove, offMove, onWalk, offWalk, onConfirm, onChange;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(this);

            Application.targetFrameRate = 60;
            PIA = new();
        }

        private void OnEnable()
        {
            PIA.Player.Move.performed       += onMove       = ctx =>
                { MoveInput = ctx.ReadValue<Vector2>(); OnMove?.Invoke(); };
            PIA.Player.Move.canceled        += offMove      = ctx =>
                { MoveInput = Vector2.zero;             OffMove?.Invoke(); };
            PIA.Player.Walk.performed       += onWalk       = ctx =>
                { WalkInput = ctx.ReadValue<Vector2>(); OnWalk?.Invoke(); };
            PIA.Player.Walk.canceled        += offWalk      = ctx =>
                { WalkInput = Vector2.zero;             OffWalk?.Invoke(); };
            PIA.Player.Confirm.performed    += onConfirm    = ctx => 
                { OnConfirm?.Invoke(); };
            PIA.Player.Change.performed     += onChange     = ctx => 
                { OnChange?.Invoke(); };

            PIA.Player.Enable();
        }

        private void OnDisable()
        {
            PIA.Player.Move.performed       -= onMove;
            PIA.Player.Move.canceled        -= offMove;
            PIA.Player.Walk.performed       -= onWalk;
            PIA.Player.Walk.canceled        -= offWalk;
            PIA.Player.Confirm.performed    -= onConfirm;
            PIA.Player.Change.performed     -= onChange;

            PIA.Player.Disable();
        }

        private void OnDestroy()
        {
            PIA.Dispose();
        }
        
        private void Start()
        {
            if (!serial) serial = GetComponent<SerialReceive>();
        }

        private void Update()
        {
            if (!serial.isConnected) return;

            RawInput = serial.cleanAccel;
            HandleNodeInput(RawInput.x, RawInput.y, RawInput.z);
        }

        private void HandleNodeInput(float x, float y, float z)
        {
            if (!UseFixedInputs)
            {
                MoveInput = new Vector2(-y, x);
                return;
            }

            float newX = 0;
            if (x < -2.0f)      newX = 1;
            else if (x > 2.0f)  newX = -1;
            float newY = 0;
            if (y < -2.0f)      newY = 1;
            else if (y > 2.0f)  newY = -1;

            MoveInput = new Vector2(newY, newX);
        }

        public void ToggleFixedInputs()
        {
            UseFixedInputs = !UseFixedInputs;
        }
    }
}