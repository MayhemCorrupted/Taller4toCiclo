<?php
include("connection.php");

$user_id = isset($_POST['user_id']) ? intval($_POST['user_id']) : 0;
$slot_index = isset($_POST['slot_index']) ? intval($_POST['slot_index']) : 0;
$nickname = isset($_POST['nickname']) ? trim($_POST['nickname']) : "Faulvalier";
$zone_name = isset($_POST['zone_name']) ? trim($_POST['zone_name']) : "Stage1_Bosque";
$save_json = isset($_POST['save_json']) ? $_POST['save_json'] : "";

$zone_id = 1;
$zone_sql = "SELECT zone_id FROM Zones WHERE zone_name = ? LIMIT 1;";
$zone_query = $mysqli->prepare($zone_sql);
$zone_query->bind_param("s", $zone_name);
$zone_query->execute();
$zone_res = $zone_query->get_result();
if ($zone_row = $zone_res->fetch_assoc()) {
    $zone_id = intval($zone_row['zone_id']);
}
$zone_query->close();

$old_sql = "UPDATE Characters
            INNER JOIN Save_Slots ON Characters.character_id = Save_Slots.character_id
            SET Characters.is_deleted = 1
            WHERE Save_Slots.user_id = ? AND Save_Slots.slot_index = ? AND Characters.result = 'active';";
$old_query = $mysqli->prepare($old_sql);
$old_query->bind_param("ii", $user_id, $slot_index);
$old_query->execute();
$old_query->close();

$sql = "INSERT INTO Characters (user_id, nickname, save_json, result, play_time, zone_id)
        VALUES (?, ?, ?, 'active', 0, ?);";

$query = $mysqli->prepare($sql);
$query->bind_param("issi", $user_id, $nickname, $save_json, $zone_id);

if ($query->execute()) {
    $new_character_id = intval($mysqli->insert_id);
    $query->close();

    $slot_sql = "INSERT INTO Save_Slots (user_id, slot_index, character_id)
                 VALUES (?, ?, ?)
                 ON DUPLICATE KEY UPDATE character_id = VALUES(character_id);";
    $slot_query = $mysqli->prepare($slot_sql);
    $slot_query->bind_param("iii", $user_id, $slot_index, $new_character_id);
    $slot_query->execute();
    $slot_query->close();

    echo json_encode(array(
        "success" => true,
        "character_id" => $new_character_id
    ));
} else {
    $query->close();
    echo json_encode(array(
        "success" => false,
        "message" => "error al crear personaje"
    ));
}

$mysqli->close();
?>