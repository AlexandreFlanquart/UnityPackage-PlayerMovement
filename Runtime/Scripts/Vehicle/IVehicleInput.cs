
using System;
using UnityEngine;

namespace MyUnityPackage.Controller
{
    [System.Obsolete("Vehicles are no longer maintained and will be removed from this package.")]
    public interface IVehicleInput 
    {
        public Vector2 MovementInput { get; set; }
        public bool IsDrifting { get; set; }

        public Action<bool> OnKlaxonAction { get; set;}
        public Action<bool> OnDriftAction { get; set;}
        public Action OnHeadLightAction { get; set;}
        public void EnableVehicleInput();
        public void DisableVehicleInput();
    }
}

