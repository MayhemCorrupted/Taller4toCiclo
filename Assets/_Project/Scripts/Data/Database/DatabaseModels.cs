using System;
[Serializable] public class AuthResponse
{
    public bool success;
    public int user_id;
    public string username;
    public int is_tester;
    public string message;
}
[Serializable] public class CloudCharacterData
{
    public int slot_index;
    public bool is_occupied;
    public int character_id;
    public string nickname;
    public string result;
    public int score;
    public int play_time;
    public string zone_name;
    public int current_state;
    public int is_checkpoint_activated;
    public int remaining_lives;
    public int base_vesania;
    public int total_deaths;
    public int stat_vida;
    public int stat_stamina;
    public int stat_fuerza;
    public int stat_agilidad;
    public string save_json;
}
[Serializable] public class CharacterListResponse
{
    public CloudCharacterData[] characters;
}
[Serializable] public class CreateCharacterResponse
{
    public bool success;
    public int character_id;
    public string message;
}
[Serializable] public class RemainsData
{
    public string nickname;
    public float pos_x;
    public float pos_y;
    public float pos_z;
}
[Serializable] public class RemainsListResponse
{
    public RemainsData[] remains;
}
[Serializable] public class RankingEntry
{
    public string username;
    public string nickname;
    public string result;
    public int score;
    public int play_time;
}
[Serializable] public class RankingsResponse
{
    public RankingEntry[] conventional;
    public RankingEntry[] testers;
}