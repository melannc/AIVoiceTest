using System;
using UnityEngine;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;

public class VivoxSetup : MonoBehaviour
{
    private async void Start()
    {
        try
        {
            await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            await VivoxService.Instance.InitializeAsync();

            Debug.Log("Vivox initialized.");
        }
        catch (Exception e)
        {
            // async void swallows exceptions silently, so log them here
            Debug.LogError($"Vivox setup failed: {e}");
        }
    }
}