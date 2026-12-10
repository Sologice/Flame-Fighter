using UnityEngine;
using FlameFighter.Input;

namespace FlameFighter.Player
{
    public class PlayerMovement : MonoBehaviour
    {
        private static readonly int IsSprayingHash = Animator.StringToHash("IsSpraying");
        [SerializeField] private Animator animSpray;
        [SerializeField] private Camera camPlayer;

        [Header("Movement Settings")]
        [SerializeField] bool isMoving = false;
        [SerializeField] private Vector2 moveInput;
        [SerializeField] private Vector2 moveSpeed = new(50f, 50f);
        [SerializeField] private float walkSpeed = 5f;
        [SerializeField] private Terrain targetTerrain;
        [SerializeField] private float terrainHeightOffset = 0f;
        [SerializeField] private bool preserveInitialHeightOffset = true;
        [SerializeField] private Vector2 aimSpeed = new(50f, 20f);
        [SerializeField] private Vector3 aimInput;
        [SerializeField] private Vector2 aimXMinMax = new(-45f, 15f);

        private CharacterController characterController;
        private float resolvedHeightOffset;
        private float verticalVelocity;

        [Header("Spraying Settings")]
        [SerializeField] private bool isSPraying = true;

        private void Start()
        {
            if (!camPlayer)
                camPlayer = GetComponentInChildren<Camera>();
            if (!animSpray)
                animSpray = GetComponentInChildren<Animator>();
            characterController = GetComponent<CharacterController>();

            if (targetTerrain == null)
                targetTerrain = Terrain.activeTerrain;

            if (preserveInitialHeightOffset && targetTerrain != null)
            {
                float startGroundY = targetTerrain.SampleHeight(transform.position) + targetTerrain.transform.position.y;
                resolvedHeightOffset = Mathf.Max(0f, transform.position.y - startGroundY) + terrainHeightOffset;
            }
            else
            {
                resolvedHeightOffset = terrainHeightOffset;
            }
        }

        private void FixedUpdate()
        {
            if (InputManager.Instance == null) return;
            MovePlayer();
            WalkPlayer();
            AnimPlayer();
        }

        private void OnEnable()
        {
            if (InputManager.Instance != null)
                InputManager.Instance.OnChange += OnChange;
        }

        private void OnDisable()
        {
            if (InputManager.Instance != null)
                InputManager.Instance.OnChange -= OnChange;
        }

        private void OnChange()
        {
            InputManager.Instance.ToggleFixedInputs();
        }

        private void MovePlayer()
        {
            moveInput = Time.fixedDeltaTime * InputManager.Instance.MoveInput;
            
            if (isMoving) 
            {
                moveInput *= moveSpeed;
            }
            else
            {
                moveInput *= aimSpeed;

                aimInput.x = Mathf.Clamp(aimInput.x - moveInput.y, aimXMinMax.x, aimXMinMax.y);
                aimInput.y += moveInput.x;
                transform.localRotation = Quaternion.Euler(aimInput);
            }

            // Debug.Log($"Moving by {(moveInput, 0f)}");
        }

        private void WalkPlayer()
        {
            Vector2 walk = InputManager.Instance.WalkInput;

            Transform basis = camPlayer != null ? camPlayer.transform : transform;
            Vector3 forward = Vector3.ProjectOnPlane(basis.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(basis.right, Vector3.up).normalized;
            Vector3 horizontalDelta = (forward * walk.y + right * walk.x) * (walkSpeed * Time.fixedDeltaTime);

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

            if (walk.sqrMagnitude <= 0.0001f) return;

            Vector3 nextPos = transform.position + horizontalDelta;
            if (targetTerrain == null)
                targetTerrain = Terrain.activeTerrain;

            if (targetTerrain != null)
            {
                float groundY = targetTerrain.SampleHeight(nextPos) + targetTerrain.transform.position.y;
                nextPos.y = groundY + resolvedHeightOffset;
            }

            transform.position = nextPos;
        }

        private void AnimPlayer()
        {
            animSpray.SetBool(IsSprayingHash, isSPraying);
        }
    }
}