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
    public ulong playerId;
    public HiveData hiveData;
    public Vector2Int axialOffset;
    public PlayerResources playerResources;
}