
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

public class InteractableSwitch : Interactable
{
    [Header("Switch")]
    [SerializeField] private bool toggle = true;
    [SerializeField] private bool turnedOn;

    [Header("Timed Switch")]
    [SerializeField] private bool timedSwitch;
    [Min(0f)]
    [SerializeField] private float timer = 3f;

    [Header("Events")]
    [SerializeField] private UnityEvent onTurnedOn;
    [SerializeField] private UnityEvent onTurnedOff;

    private float timerRemaining;

    public bool Toggle => toggle;
    public bool TurnedOn => turnedOn;
    public bool TimedSwitch => timedSwitch;
    public float Timer => timer;

    private void Update()
    {
        if (!turnedOn || !timedSwitch)
            return;

        timerRemaining -= Time.deltaTime;

        if (timerRemaining <= 0f)
            TurnOff();
    }

    [Rpc(SendTo.Everyone)]
    public override void OnInteractRPC(
        GameObject interactor,
        Camera interactionCamera)
    {
        if (!CanInteract)
            return;

        if (toggle)
        {
            if (turnedOn)
                TurnOff();
            else
                TurnOn();

            return;
        }

        // A non-toggle interaction acts as a button press
        onTurnedOn?.Invoke();

        if (timedSwitch)
        {
            TurnOn();
        }
    }

    public void TurnOn()
    {
        if (turnedOn)
        {
            if (timedSwitch)
                timerRemaining = timer;

            return;
        }

        turnedOn = true;
        onTurnedOn?.Invoke();

        if (timedSwitch)
            timerRemaining = timer;
    }

    public void TurnOff()
    {
        if (!turnedOn)
            return;

        turnedOn = false;
        timerRemaining = 0f;

        onTurnedOff?.Invoke();
    }
}
