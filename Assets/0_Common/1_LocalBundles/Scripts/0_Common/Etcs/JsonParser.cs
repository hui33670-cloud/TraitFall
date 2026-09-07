using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Net.Json;

public class JsonParser
{
    public JsonParser()
    {
    
    }
    public string Parse(string jsonString, string key)
    {
        int index = jsonString.IndexOf(key);
        string resultString = "0";
        if (index < 0)
            return resultString;

        JsonTextParser parser = new JsonTextParser();
        JsonObject obj = parser.Parse(jsonString);
        JsonObjectCollection col = (JsonObjectCollection)obj;
        if (col[key] == null)
            return resultString;

        String value = (String)col[key].GetValue();
        if (value.Length <= 0)
            return resultString; 

        return (String)col[key].GetValue();
    }

    public string GetString(string jsonString, string key)
    {
        JsonTextParser parser = new JsonTextParser();
        JsonObject obj = parser.Parse(jsonString);
        JsonObjectCollection col = (JsonObjectCollection)obj;

        return (String)col[key].GetValue();
    }
    public JsonArrayCollection GetArray(string jsonString, string key)
    {
        JsonTextParser parser = new JsonTextParser();
        JsonObject obj = parser.Parse(jsonString);
        JsonObjectCollection col = (JsonObjectCollection)obj;

        return (JsonArrayCollection)col[key];
    }
    public string GetInt(string jsonString, string key)
    {
        JsonTextParser parser = new JsonTextParser();
        JsonObject obj = parser.Parse(jsonString);

        JsonObjectCollection col = (JsonObjectCollection)obj;

        object valueObject = col[key].GetValue();
        string resultValue = valueObject.ToString();

        return resultValue;
    }
}
