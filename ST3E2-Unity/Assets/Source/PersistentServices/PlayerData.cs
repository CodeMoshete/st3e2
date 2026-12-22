using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class PlayerDataBlob
{
    public List<string> IntKeys;
    public List<int> IntValues;
    
    public List<string> StringKeys;
    public List<string> StringValues;
}

public class PlayerData
{
    private static readonly string PLAYER_DATA_DIR = Path.Combine(Application.persistentDataPath, "player");
    private const string PLAYER_DATA_FILE = "playerdata.txt";
    private readonly string PLAYER_DATA_PATH = Path.Combine(PLAYER_DATA_DIR, PLAYER_DATA_FILE);

    private const string PLAYER_DATA_FILE_JSON = "playerdata.json";
    private readonly string PLAYER_DATA_PATH_JSON = Path.Combine(PLAYER_DATA_DIR, PLAYER_DATA_FILE_JSON);

    private PlayerDataBlob playerData;
    private Dictionary<string, int> playerStats;
    private Dictionary<string, string> playerStrings;

    private static PlayerData instance;
    public static PlayerData Instance {
        get
        {
            if (instance == null)
            {
                instance = new PlayerData();
            }
            return instance;
        }
    }

    public PlayerData()
    {
        playerStats = new Dictionary<string, int>();
        playerStrings = new Dictionary<string, string>();
        LoadStats();
    }

    public void SetStat(string statName, int value)
    {
        if (!playerStats.ContainsKey(statName))
        {
            playerStats.Add(statName, 0);
        }

        playerStats[statName] = value;
    }

    public void IncrementStat(string statName, int increment)
    {
        if (!playerStats.ContainsKey(statName))
        {
            playerStats.Add(statName, 0);
        }

        playerStats[statName] += increment;
    }

    public int GetStat(string statName)
    {
        int val = 0;
        if (playerStats.ContainsKey(statName))
        {
            val = playerStats[statName];
        }
        return val;
    }

    public string GetString(string statName)
    {
        string returnString = string.Empty;
        if (playerStrings.ContainsKey(statName))
        {
            returnString = playerStrings[statName];
        }
        return returnString;
    }

    public void SetString(string statName, string value)
    {
        if (!playerStrings.ContainsKey(statName))
        {
            playerStrings.Add(statName, value);
        }
        else
        {
            playerStrings[statName] = value;
        }
    }

    public void SaveStats()
    {
        if (!Directory.Exists(PLAYER_DATA_DIR))
        {
            Directory.CreateDirectory(PLAYER_DATA_DIR);
        }

        if (!File.Exists(PLAYER_DATA_FILE))
        {
            FileStream createStream = File.Create(PLAYER_DATA_PATH);
            createStream.Close();
        }

        // StreamWriter stream = new StreamWriter(PLAYER_DATA_PATH, false);
        // foreach(KeyValuePair<string, int> pair in playerStats)
        // {
        //     string line = pair.Key + ":" + pair.Value;
        //     stream.WriteLine(line);
        // }
        // stream.Close();

        playerData.IntKeys.Clear();
        playerData.IntValues.Clear();
        foreach (KeyValuePair<string, int> pair in playerStats)
        {
            playerData.IntKeys.Add(pair.Key);
            playerData.IntValues.Add(pair.Value);
        }

        playerData.StringKeys.Clear();
        playerData.StringValues.Clear();
        foreach (KeyValuePair<string, string> pair in playerStrings)
        {
            playerData.StringKeys.Add(pair.Key);
            playerData.StringValues.Add(pair.Value);
        }

        string jsonText = JsonUtility.ToJson(playerData);
        File.WriteAllText(PLAYER_DATA_PATH_JSON, jsonText);
    }

    private void LoadStats()
    {
        // if (Directory.Exists(PLAYER_DATA_DIR) && File.Exists(PLAYER_DATA_FILE))
        // {
        //     PlayerStats.Clear();
        //     StreamReader reader = new StreamReader(PLAYER_DATA_PATH);
        //     string line = reader.ReadLine();
        //     while (line != null)
        //     {
        //         string[] splitStr = line.Split(':');
        //         PlayerStats.Add(splitStr[0], int.Parse(splitStr[1]));
        //         line = reader.ReadLine();
        //     }
        //     reader.Close();
        // }

        if (Directory.Exists(PLAYER_DATA_DIR) && File.Exists(PLAYER_DATA_FILE_JSON))
        {
            playerStats.Clear();
            string fileContent = File.ReadAllText(PLAYER_DATA_FILE_JSON);
            playerData = JsonUtility.FromJson<PlayerDataBlob>(fileContent);
            
            playerStats = new Dictionary<string, int>();
            for (int i = 0, count = playerData.IntKeys.Count; i < count; ++i)
            {
                playerStats.Add(playerData.IntKeys[i], playerData.IntValues[i]);
            }

            playerStrings = new Dictionary<string, string>();
            for (int i = 0, count = playerData.IntKeys.Count; i < count; ++i)
            {
                playerStrings.Add(playerData.StringKeys[i], playerData.StringValues[i]);
            }
        }
    }
}
