using MyUnityPackage.Controller;
using UnityEngine;

[System.Obsolete("Vehicles are no longer maintained and will be removed from this package.")]
public class VehicleEffects : MonoBehaviour
{
    [SerializeField] WheelController rearLeft;
    [SerializeField] WheelController rearRight;

    void Start()
    {
        IVehicleInput vehicleInput= GetComponent<IVehicleInput>();
        vehicleInput.OnDriftAction += OnDrift;
    }
    void OnDrift(bool isActive)
    {
        rearLeft.GetComponentInChildren<TrailRenderer>().emitting = isActive;
        rearRight.GetComponentInChildren<TrailRenderer>().emitting = isActive;
    }
}
