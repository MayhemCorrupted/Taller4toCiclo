<?php
include("connection.php");

$username = $_POST['username'];
$password = $_POST['password'];

$sql = "SELECT Users.user_id, Users.username, Users.is_tester
FROM Users
WHERE Users.username = ? AND Users.password_ = ?;";

$query = $mysqli->prepare($sql);
$query->bind_param("ss", $username, $password);
$query->execute();
$result = $query->get_result();

if ($row = $result->fetch_assoc()) {
    echo json_encode(array(
        "success" => true,
        "user_id" => intval($row['user_id']),
        "username" => $row['username'],
        "is_tester" => intval($row['is_tester'])
    ));
} else {
    echo json_encode(array(
        "success" => false,
        "message" => "Usuario o contraseña incorrectos"
    ));
}

$query->close();
$mysqli->close();
?>