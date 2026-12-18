using UnityEngine;
using FlameFighter.Input;

namespace FlameFighter.Player
{
    public class PlayerMovement : MonoBehaviour
    {
        private static readonly int IsSprayingHash = Animator.StringToHash("IsSpraying");
        [SerializeField] private Animator animPlayer;
        [SerializeField] private Camera camPlayer;
        [SerializeField] private Terrain targetTerrain;
        [SerializeField] private CharacterController characterController;

        [Header("Movement Settings")]
        [SerializeField] private bool isMoving = false;
        [SerializeField] private bool preserveInitialHeightOffset = true;
        [SerializeField] private float aimSpeedX = 40f;
        [SerializeField] private float aimSpeedY = 40f;
        [SerializeField] private float moveSpeedY = 40f;
        [SerializeField] private Vector2 moveInput;
        [SerializeField] private Vector2 aimXMinMax = new(-45f, 15f);
        [SerializeField] private Vector3 aimInput;

        private float resolvedHeightOffset;
        private float verticalVelocity;

        [Header("Spraying Settings")]
        [SerializeField] private bool isSPraying = true;

        private void Start()
        {
            if (!camPlayer)
                camPlayer = GetComponentInChildren<Camera>();
            if (!animPlayer)
                animPlayer = GetComponentInChildren<Animator>();
            characterController = GetComponent<CharacterController>();

            if (targetTerrain == null)
                targetTerrain = Terrain.activeTerrain;

            if (preserveInitialHeightOffset && targetTerrain != null)
            {
                float startGroundY = targetTerrain.SampleHeight(transform.position) + targetTerrain.transform.position.y;
                resolvedHeightOffset = Mathf.Max(0f, transform.position.y - startGroundY);
            }
            else
            {
                resolvedHeightOffset = 0;
            }
        }

        private void FixedUpdate()
        {
            if (!InputManager.Instance) return;
            MovePlayer();
            AnimPlayer();
        }

        private void OnEnable()
        {
            if (!InputManager.Instance)
                InputManager.Instance.OnChange += OnChange;
        }

        private void OnDisable()
        {
            if (!InputManager.Instance)
                InputManager.Instance.OnChange -= OnChange;
        }

        private void OnChange()
        {
            InputManager.Instance.ToggleFixedInputs();
        }

        private void MovePlayer()
        {
            moveInput = Time.fixedDeltaTime * InputManager.Instance.MoveInput;

            moveInput.x *= aimSpeedX;
            aimInput.y += moveInput.x;
            transform.localRotation = Quaternion.Euler(aimInput);

            if (!isMoving) 
            {
                moveInput.y *= aimSpeedY;
                aimInput.x = Mathf.Clamp(aimInput.x - moveInput.y, aimXMinMax.x, aimXMinMax.y);
                transform.localRotation = Quaternion.Euler(aimInput);
                return;
            }

            moveInput.y *= moveSpeedY;

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 horizontalDelta = moveInput.y * forward;

            if (characterController != null && characterController.enabled)
            {
                if (characterController.isGrounded && verticalVelocity < 0f)
                    verticalVelocity = -2f;
                else
                    verticalVelocity += Physics.gravity.y * Time.fixedDeltaTime;

                Vector3 move = horizontalDelta + Vector3.up * (verticalVelocity * Time.fixedDeltaTime);
                characterController.Move(move);
                return;
            }

            if (moveInput.sqrMagnitude <= 0.0001f) return;

            Vector3 nextPos = transform.position + horizontalDelta;

            if (targetTerrain != null)
            {
                float groundY = targetTerrain.SampleHeight(nextPos) + targetTerrain.transform.position.y;
                nextPos.y = groundY + resolvedHeightOffset;
            }

            transform.position = nextPos;

            // Debug.Log($"Moving by {(moveInput, 0f)}");
        }

        private void AnimPlayer()
        {
            animPlayer.SetBool(IsSprayingHash, isSPraying);
        }
    }
}