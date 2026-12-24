using UnityEngine;

public enum InteractionType
{
    PickUp,
    Use,
    Open,
    Close,
    Talk,
    Shop,
    Drive
}

public interface IInteractable
{
    bool CanInteract { get; }
    InteractionType InteractionType { get; }

    void OnHoverStart();
    void OnHoverStop();

    void OnInteractRPC(GameObject interactor, Camera interactionCamera);
}