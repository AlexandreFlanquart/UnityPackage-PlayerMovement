using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MyUnityPackage.Controller.EditorTests
{
    /// <summary>Builds the objects under test. Unity messages (Awake, OnDisable...) never run in EditMode: tests send them by reflection.</summary>
    public abstract class ControllerTestBase
    {
        private const BindingFlags Declared =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void DestroyObjects()
        {
            foreach (GameObject created in _objects)
                if (created != null) Object.DestroyImmediate(created);
            _objects.Clear();
        }

        protected GameObject Create(string name)
        {
            var created = new GameObject(name);
            _objects.Add(created);
            return created;
        }

        protected static void Send(MonoBehaviour target, string message)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                MethodInfo method = type.GetMethod(message, Declared);
                if (method == null) continue;
                method.Invoke(target, null);
                return;
            }
            Assert.Fail($"{target.GetType().Name} has no {message}()");
        }

        protected static void Set(object target, string field, object value) => Field(target, field).SetValue(target, value);

        protected static T Get<T>(object target, string field) => (T)Field(target, field).GetValue(target);

        private static FieldInfo Field(object target, string field)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo info = type.GetField(field, Declared);
                if (info != null) return info;
            }
            throw new MissingFieldException(target.GetType().Name, field);
        }
    }

    /// <summary>Input driven by the tests.</summary>
    public class FakePlayerInput : MonoBehaviour, IPlayerMovement
    {
        public event Action OnJumpPressed;
        public event Action<Vector2> OnMoveEvent;
        public event Action<Vector2> OnLookEvent;
        public event Action OnSprintStarted;
        public event Action OnSprintCanceled;

        public event Action OnJumpReleased { add { } remove { } }
        public event Action OnCrouchStarted { add { } remove { } }
        public event Action OnCrouchCanceled { add { } remove { } }
        public event Action<Vector2> OnClickPressed { add { } remove { } }

        public void Jump() => OnJumpPressed?.Invoke();
        public void Move(Vector2 value) => OnMoveEvent?.Invoke(value);
        public void Look(Vector2 value) => OnLookEvent?.Invoke(value);
        public void StartSprint() => OnSprintStarted?.Invoke();
        public void CancelSprint() => OnSprintCanceled?.Invoke();
    }
}
