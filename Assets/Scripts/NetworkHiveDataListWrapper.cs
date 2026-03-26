using System;
using System.Collections.Generic;
using SaveAndLoad;
using UnityEngine;

[Serializable]
public class NetworkHiveDataListWrapper
{
    public List<NetworkHiveData> dataList;
}

[Serializable]
public class NetworkHiveData
{
    /// NetworkManager.Singleton.LocalClientId
    public ulong playerId; 
    public HiveData hiveData;
    // public Vector3 offsetPosition;
    public Vector2Int axialOffset;
}