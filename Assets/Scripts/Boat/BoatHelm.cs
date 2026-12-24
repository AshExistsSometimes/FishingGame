using Unity.Netcode;
using UnityEngine;

[DefaultExecutionOrder(-200)]
public class BoatHelm : Mountable
{
    [Header("Boat")]
    [SerializeField] private BoatController boatController;

    protected override void Awake()
    {
        base.Awake();

        if (boatController == null)
            boatController = GetComponentInParent<BoatController>();
    }

    private void Update()
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer ||
            boatController == null ||
            Manager == null)
            return;

        PlayerController occupant =
            Manager.GetOccupant(MountableId);

        Vector2 input = occupant != null
            ? occupant.MountInput
            : Vector2.zero;

        boatController.SetHelmInput(input);
    }
}