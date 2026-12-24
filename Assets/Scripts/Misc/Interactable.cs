
using UnityEngine;
using UnityEngine.Events;

public class Interactable : MonoBehaviour, IInteractable
{
    [Header("Interaction")]
    [SerializeField] protected Collider interactionCollider;
    [SerializeField] protected InteractionType interactionType = InteractionType.Use;

    [Header("Hover Events")]
    [SerializeField] private UnityEvent onHoverStart;
    [SerializeField] private UnityEvent onHoverStop;

    public Collider InteractionCollider => interactionCollider;
    public InteractionType InteractionType => interactionType;

    public virtual bool CanInteract =>
        interactionCollider != null &&
        interactionCollider.enabled &&
        gameObject.activeInHierarchy;

    protected virtual void Awake()
    {
        if (interactionCollider == null)
        {
            Debug.LogWarning(
                $"{name} has no Interaction Collider assigned",
                this);
        }
    }

    public bool IsInteractionCollider(Collider hitCollider)
    {
        return interactionCollider != null &&
               hitCollider == interactionCollider;
    }

    public virtual void OnHoverStart()
    {
        onHoverStart?.Invoke();
    }

    public virtual void OnHoverStop()
    {
        onHoverStop?.Invoke();
    }

    public virtual void OnInteractRPC(
        GameObject interactor,
        Camera interactionCamera)
    {
    }
}
