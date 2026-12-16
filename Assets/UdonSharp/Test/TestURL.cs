using TMPro;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class TestURL : UdonSharpBehaviour
{
	[SerializeField] private TextMeshProUGUI t;
#if UNITY_ANDROID
	[UdonSynced] private string url;
	private int counter = 0;
#else
	[UdonSynced] private VRCUrl url;
#endif
	public override void Interact()
	{
#if UNITY_ANDROID
		Networking.SetOwner(Networking.LocalPlayer, gameObject);
		url = "https://www.youtube.com/" + counter++;
		RequestSerialization();
#endif
	}

	public override void OnDeserialization()
	{
#if !UNITY_ANDROID
		t.text = url.Get();
#endif
	}
}