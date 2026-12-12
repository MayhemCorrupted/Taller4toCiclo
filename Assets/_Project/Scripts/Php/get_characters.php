<?php
include("connection.php");

$user_id = intval($_POST['user_id']);

$sql = "SELECT Save_Slots.slot_index,
               Characters.character_id,
               Characters.nickname,
               Characters.result,
               Characters.score,
               Characters.play_time,
               Zones.zone_name,
               Characters.current_state,
               Characters.is_checkpoint_activated,
               Characters.remaining_lives,
               Characters.base_vesania,
               Characters.total_deaths,
               Characters.stat_vida,
               Characters.stat_stamina,
               Characters.stat_fuerza,
               Characters.stat_agilidad,
               Characters.save_json
        FROM Save_Slots
        LEFT JOIN Characters
            ON Save_Slots.character_id = Characters.character_id
            AND Characters.user_id = Save_Slots.user_id
            AND Characters.is_deleted = 0
        LEFT JOIN Zones
            ON Characters.zone_id = Zones.zone_id
        WHERE Save_Slots.user_id = ?
        ORDER BY Save_Slots.slot_index ASC;";

$query = $mysqli->prepare($sql);
$query->bind_param("i", $user_id);
$query->execute();
$result = $query->get_result();

$list = array();
while ($row = $result->fetch_assoc()) {
    $is_occupied = ($row['character_id'] !== null);

    $item = array(
        "slot_index" => intval($row['slot_index']),
        "is_occupied" => $is_occupied,
        "character_id" => $is_occupied ? intval($row['character_id']) : -1,
        "nickname" => $is_occupied ? $row['nickname'] : "",
        "result" => ($is_occupied && $row['result'] !== null) ? $row['result'] : "",
        "score" => ($is_occupied && $row['score'] !== null) ? intval($row['score']) : 0,
        "play_time" => ($is_occupied && $row['play_time'] !== null) ? intval($row['play_time']) : 0,
        "zone_name" => ($is_occupied && $row['zone_name'] !== null) ? $row['zone_name'] : "Stage1_Bosque",
        "current_state" => ($is_occupied && $row['current_state'] !== null) ? intval($row['current_state']) : 0,
        "is_checkpoint_activated" => ($is_occupied && $row['is_checkpoint_activated'] !== null) ? intval($row['is_checkpoint_activated']) : 0,
        "remaining_lives" => ($is_occupied && $row['remaining_lives'] !== null) ? intval($row['remaining_lives']) : 0,
        "base_vesania" => ($is_occupied && $row['base_vesania'] !== null) ? intval($row['base_vesania']) : 0,
        "total_deaths" => ($is_occupied && $row['total_deaths'] !== null) ? intval($row['total_deaths']) : 0,
        "stat_vida" => ($is_occupied && $row['stat_vida'] !== null) ? intval($row['stat_vida']) : 1,
        "stat_stamina" => ($is_occupied && $row['stat_stamina'] !== null) ? intval($row['stat_stamina']) : 1,
        "stat_fuerza" => ($is_occupied && $row['stat_fuerza'] !== null) ? intval($row['stat_fuerza']) : 1,
        "stat_agilidad" => ($is_occupied && $row['stat_agilidad'] !== null) ? intval($row['stat_agilidad']) : 1,
        "save_json" => ($is_occupied && $row['save_json'] !== null) ? $row['save_json'] : ""
    );

    $list[] = $item;
}

echo json_encode(array("characters" => $list));

$query->close();
$mysqli->close();
?>