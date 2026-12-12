<?php
include("connection.php");

$character_id = isset($_POST['character_id']) ? intval($_POST['character_id']) : 0;
$score = isset($_POST['score']) ? intval($_POST['score']) : 0;
$play_time = isset($_POST['play_time']) ? intval($_POST['play_time']) : 0;
$zone_name = isset($_POST['zone_name']) ? trim($_POST['zone_name']) : "Stage1_Bosque";
$current_state = isset($_POST['current_state']) ? intval($_POST['current_state']) : 0;
$is_checkpoint_activated = isset($_POST['is_checkpoint_activated']) ? intval($_POST['is_checkpoint_activated']) : 0;
$remaining_lives = isset($_POST['remaining_lives']) ? intval($_POST['remaining_lives']) : 0;
$base_vesania = isset($_POST['base_vesania']) ? intval($_POST['base_vesania']) : 0;
$total_deaths = isset($_POST['total_deaths']) ? intval($_POST['total_deaths']) : 0;
$stat_vida = isset($_POST['stat_vida']) ? intval($_POST['stat_vida']) : 1;
$stat_stamina = isset($_POST['stat_stamina']) ? intval($_POST['stat_stamina']) : 1;
$stat_fuerza = isset($_POST['stat_fuerza']) ? intval($_POST['stat_fuerza']) : 1;
$stat_agilidad = isset($_POST['stat_agilidad']) ? intval($_POST['stat_agilidad']) : 1;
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

$sql = "UPDATE Characters 
        SET score = ?,
            play_time = ?,
            zone_id = ?,
            current_state = ?,
            is_checkpoint_activated = ?,
            remaining_lives = ?,
            base_vesania = ?,
            total_deaths = ?,
            stat_vida = ?,
            stat_stamina = ?,
            stat_fuerza = ?,
            stat_agilidad = ?,
            save_json = ?
        WHERE character_id = ? AND result = 'active' AND is_deleted = 0;";

$query = $mysqli->prepare($sql);
$query->bind_param(
    "iiiiiiiiiiiisi",
    $score,
    $play_time,
    $zone_id,
    $current_state,
    $is_checkpoint_activated,
    $remaining_lives,
    $base_vesania,
    $total_deaths,
    $stat_vida,
    $stat_stamina,
    $stat_fuerza,
    $stat_agilidad,
    $save_json,
    $character_id
);

if ($query->execute()) {
    echo json_encode(array("success" => true));
} else {
    echo json_encode(array("success" => false, "message" => "Error al guardar progreso"));
}

$query->close();
$mysqli->close();
?>