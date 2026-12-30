using System;
using System.Collections.Generic;
using EditSystem.CellEditMode;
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
    public PlayerNumTag playerNumTag; // chosen by the host, so every peer shows the same colours
    public PlayerResources playerResources;
}