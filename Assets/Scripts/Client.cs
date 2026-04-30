using System;
using MirrorDI.NetworkMessages;
using UnityEngine;
using Zenject;

public class Client : MonoBehaviour
{
    INetworkMessagesService networkMessages;
    IDisposable helloSubscription;

    [Inject]
    public void Construct(INetworkMessagesService networkMessages)
    {
        this.networkMessages = networkMessages;
    }

    void Start()
    {
        if (networkMessages == null)
        {
            Debug.LogError("Client was not injected. Add SceneContext and NetworkMessagesInstaller to the scene.");
            return;
        }

        helloSubscription = networkMessages.Subscribe<HelloMessage>(OnHelloMessage);
    }

    void OnDestroy()
    {
        helloSubscription?.Dispose();
    }

    void OnHelloMessage(HelloMessage message)
    {
        Debug.Log(message.Text);
    }
}
