using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;

public class VivoxSetup : MonoBehaviour
{
    [SerializeField] private string echoChannelName = "EchoTest";

    private async void Start()
    {
        try
        {
            await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            await VivoxService.Instance.InitializeAsync();
            Debug.Log("Vivox initialized.");

            // Must be logged in to Vivox before joining any channel
            await VivoxService.Instance.LoginAsync();
            Debug.Log("Logged in to Vivox.");

            await JoinEchoChannel();
        }
        catch (Exception e)
        {
            // async void swallows exceptions silently, so log them here
            Debug.LogError($"Vivox setup failed: {e}");
        }
    }

    private async Task JoinEchoChannel()
    {
        try
        {
            await VivoxService.Instance.JoinEchoChannelAsync(echoChannelName, ChatCapability.AudioOnly);
            Debug.Log("Joined echo channel.");
        }
        catch (Exception e)
        {
            Debug.LogError($"Did not join the echo channel: {e}");
        }
    }
}