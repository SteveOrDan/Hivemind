using UnityEngine;

public class RandomMover : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float speed = 3.0f;
    [SerializeField] private float changeInterval = 2.0f;

    private Vector3 _currentDirection;
    private float _timer;

    void Start()
    {
        PickRandomDirection();
    }

    void Update()
    {
        transform.Translate(_currentDirection * (speed * Time.deltaTime));

        _timer += Time.deltaTime;
        if (_timer >= changeInterval)
        {
            PickRandomDirection();
            _timer = 0;
        }
    }

    void PickRandomDirection()
    {
        _currentDirection = Random.onUnitSphere;

        _currentDirection.z = 0; 
    }
}