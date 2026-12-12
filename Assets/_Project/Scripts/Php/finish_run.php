<?php
include("connection.php");

$character_id = intval($_POST['character_id']);
$run_result = $_POST['result'];
$score = intval($_POST['score']);
$play_time = intval($_POST['play_time']);

if ($run_result == "lose") {
    $zone_name = $_POST['zone_name'];
    $pos_x = floatval($_POST['pos_x']);
    $pos_y = floatval($_POST['pos_y']);
    $pos_z = floatval($_POST['pos_z']);

    $zone_sql = "SELECT Zones.zone_id FROM Zones WHERE Zones.zone_name = ?;";
    $zone_query = $mysqli->prepare($zone_sql);
    $zone_query->bind_param("s", $zone_name);
    $zone_query->execute();
    $zone_res = $zone_query->get_result();

    $zone_id = 1;
    if ($zone_row = $zone_res->fetch_assoc()) {
        $zone_id = intval($zone_row['zone_id']);
    }
    $zone_query->close();

    $sql = "UPDATE Characters
            SET Characters.save_json = NULL,
                Characters.result = 'lose',
                Characters.score = ?,
                Characters.play_time = ?,
                Characters.zone_id = ?,
                Characters.pos_x = ?,
                Characters.pos_y = ?,
                Characters.pos_z = ?
            WHERE Characters.character_id = ?;";

    $query = $mysqli->prepare($sql);
    $query->bind_param("iiidddi", $score, $play_time, $zone_id, $pos_x, $pos_y, $pos_z, $character_id);
} else {
    $sql = "UPDATE Characters
            SET Characters.save_json = NULL,
                Characters.result = 'win',
                Characters.score = ?,
                Characters.play_time = ?
            WHERE Characters.character_id = ?;";

    $query = $mysqli->prepare($sql);
    $query->bind_param("iii", $score, $play_time, $character_id);
}

if ($query->execute()) {
    echo json_encode(array("success" => true));
} else {
    echo json_encode(array("success" => false, "message" => "error al enviar partida terminada"));
}

$query->close();
$mysqli->close();
?>