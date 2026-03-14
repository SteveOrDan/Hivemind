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
    public ulong playerId; // NetworkManager.Singleton.LocalClientId
    public HiveData hiveData;
    public Vector3 offsetPosition;
}