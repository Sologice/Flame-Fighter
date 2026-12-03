using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    private static readonly int IsSprayingHash = Animator.StringToHash("IsSpraying");
    [SerializeField] private Animator animSpray;
    [SerializeField] private ParticleSystem partSpray;
    [SerializeField] private Camera camPlayer;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 50f;
    [SerializeField] private Vector2 moveInput;
    [SerializeField] private Vector3 rot;
    [SerializeField] private float rotXMin = -45;
    [SerializeField] private float rotXMax = 15;

    [Header("Spraying Settings")]
    [SerializeField] private bool isSPraying = true;

    private void Start()
    {
        if (!camPlayer)
            camPlayer = GetComponentInChildren<Camera>();
        if (!animSpray)
            animSpray = GetComponentInChildren<Animator>();
        if (!partSpray)
            partSpray = GetComponentInChildren<ParticleSystem>();

        var main = partSpray.main;
        main.loop = true;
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
        moveInput = moveSpeed * Time.fixedDeltaTime * InputManager.Instance.MoveInput;

        rot.x = Mathf.Clamp(rot.x - moveInput.y, rotXMin, rotXMax);
        rot.y += moveInput.x;
        transform.localRotation = Quaternion.Euler(rot);

        // Debug.Log($"Moving by {(moveInput, 0f)}");
    }

    private void AnimPlayer()
    {
        animSpray.SetBool(IsSprayingHash, isSPraying);
    }
}