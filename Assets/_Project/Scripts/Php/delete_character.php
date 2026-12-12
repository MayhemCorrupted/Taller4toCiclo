<?php
include("connection.php");

$character_id = intval($_POST['character_id']);
$user_id = intval($_POST['user_id']);

$sql = "UPDATE Characters SET Characters.is_deleted = 1
WHERE Characters.character_id = ? AND Characters.user_id = ?;";

$query = $mysqli->prepare($sql);
$query->bind_param("ii", $character_id, $user_id);

if ($query->execute()) {
    $query->close();

    $slot_sql = "UPDATE Save_Slots SET character_id = NULL
                 WHERE user_id = ? AND character_id = ?;";
    $slot_query = $mysqli->prepare($slot_sql);
    $slot_query->bind_param("ii", $user_id, $character_id);
    $slot_query->execute();
    $slot_query->close();

    echo json_encode(array("success" => true));
} else {
    $query->close();
    echo json_encode(array("success" => false, "message" => "Error al borrar personaje"));
}

$mysqli->close();
?>