using System.Collections.Generic;
using UnityEngine;

public class ObjectPooler<T> where T : Component
{
    private readonly Transform _parent;
    private readonly Stack<T> _pool;
    private readonly T _prefab;

    public ObjectPooler(T prefab, Transform parent, int initialSize = 10)
    {
        _prefab = prefab;
        _parent = parent;
        _pool = new Stack<T>(initialSize);

        for (var i = 0; i < initialSize; i++)
        {
            var obj = Object.Instantiate(_prefab, _parent);
            obj.gameObject.SetActive(false);
            _pool.Push(obj);
        }
    }

    public T Get()
    {
        if (_pool.Count > 0)
        {
            var obj = _pool.Pop();
            obj.gameObject.SetActive(true);
            return obj;
        }
        else
        {
            var obj = Object.Instantiate(_prefab, _parent);
            return obj;
        }
    }

    public void Release(T obj)
    {
        obj.gameObject.SetActive(false);
        _pool.Push(obj);
    }
}