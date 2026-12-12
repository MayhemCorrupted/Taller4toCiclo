<?php
include("connection.php");

$username = isset($_POST['username']) ? trim($_POST['username']) : "";
$password = isset($_POST['password']) ? trim($_POST['password']) : "";
$is_tester = (isset($_POST['is_tester']) && intval($_POST['is_tester']) == 1) ? 1 : 0;

if ($username === "" || $password === "") {
    echo json_encode(array("success" => false, "message" => "Completa usuario y contraseña"));
    $mysqli->close();
    exit();
}

$check_sql = "SELECT user_id FROM Users WHERE username = ?;";
$check_query = $mysqli->prepare($check_sql);
$check_query->bind_param("s", $username);
$check_query->execute();
$check_result = $check_query->get_result();

if ($check_result->num_rows > 0) {
    echo json_encode(array(
        "success" => false,
        "message" => "El usuario ya existe"
    ));
    $check_query->close();
    $mysqli->close();
    exit();
}
$check_query->close();

$mysqli->begin_transaction();

try {
    $sql = "INSERT INTO Users (username, password_, is_tester) VALUES (?, ?, ?);";
    $query = $mysqli->prepare($sql);
    $query->bind_param("ssi", $username, $password, $is_tester);
    $query->execute();
    $new_user_id = intval($mysqli->insert_id);
    $query->close();

    $slot_sql = "INSERT INTO Save_Slots (user_id, slot_index, character_id) VALUES (?, 0, NULL), (?, 1, NULL), (?, 2, NULL);";
    $slot_query = $mysqli->prepare($slot_sql);
    $slot_query->bind_param("iii", $new_user_id, $new_user_id, $new_user_id);
    $slot_query->execute();
    $slot_query->close();

    $mysqli->commit();

    echo json_encode(array(
        "success" => true,
        "user_id" => $new_user_id,
        "username" => $username,
        "is_tester" => $is_tester,
        "message" => "Usuario registrado correctamente"
    ));
} catch (Exception $e) {
    $mysqli->rollback();
    echo json_encode(array(
        "success" => false,
        "message" => "Error al registrar usuario"
    ));
}

$mysqli->close();
?>