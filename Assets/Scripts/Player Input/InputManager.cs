using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlameFighter.Input
{
    [DefaultExecutionOrder(-100)]
    public class InputManager : MonoBehaviour
    {
        public static InputManager Instance { get; private set;}
        private PlayerInputs PIA;
        private SerialReceive receiver;

        [Header("Serial Settings")]
        [SerializeField] private string portName = "COM4";
        [SerializeField] private int baudRate = 115200;

        [Header("UNO & Move Inputs")]
        public Vector2 MoveInput;
        public Vector2 WalkInput;
        public float MoveSpeed = 2f;
        public bool UseFixedInputs;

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
            receiver = new();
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
            receiver.OpenPort(portName, baudRate);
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
            receiver.ClosePort();
        }

        private void OnDestroy()
        {
            PIA.Dispose();
        }
        
        private void Update()
        {
            receiver.ReadPort();

            if (!receiver.isNewData) return;

            string[] raw = receiver.newData;
            receiver.isNewData = false;

            if (raw == null || raw.Length != 3) return;

            float x = float.Parse(raw[0]);
            float y = float.Parse(raw[1]);
            float z = float.Parse(raw[2]);

            HandleUNOInput(x, y, z);
        }

        private void HandleUNOInput(float x, float y, float z)
        {
            if (!UseFixedInputs)
            {
                MoveInput = new Vector2(y, x) / 256f * MoveSpeed;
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