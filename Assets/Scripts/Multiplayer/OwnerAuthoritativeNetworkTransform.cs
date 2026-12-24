using Unity.Netcode;
using Unity.Netcode.Components;

public class OwnerAuthoritativeNetworkTransform : NetworkTransform
{
    protected override bool OnIsServerAuthoritative()
    {
        return false;
    }
}