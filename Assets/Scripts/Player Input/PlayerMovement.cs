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
        [SerializeField] private Vector2 moveSpeed = new(40f, 40f);
        [SerializeField] private Vector2 aimSpeed = new(40f, 40f);
        [SerializeField] private Vector2 aimXMinMax = new(-45f, 15f);
        [SerializeField] private Vector3 aimInput;

        [Header("Spraying Settings")]
        [SerializeField] private bool isSPraying = true;

        private void Start()
        {
            if (!camPlayer)
                camPlayer = GetComponentInChildren<Camera>();
            if (!animSpray)
                animSpray = GetComponentInChildren<Animator>();
        }

        private void FixedUpdate()
        {
            MovePlayer();
            AnimPlayer();
        }

        private void OnEnable()
        {
            InputManager.Instance.OnChange += OnChange;
        }

        private void OnDisable()
        {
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

        private void AnimPlayer()
        {
            animSpray.SetBool(IsSprayingHash, isSPraying);
        }
    }
}