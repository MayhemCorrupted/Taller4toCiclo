<?php
header('Content-Type: application/json; charset=utf-8');
$mysqli = new mysqli("localhost", "progra262chgrupo1", "progra262chgrupo1pwd", "progra262chgrupo1_rotbound");

if ($mysqli->connect_error) {
    die(json_encode(array("success" => false, "message" => "Error de conexion con la base de datos")));
}

$mysqli->set_charset("utf8mb4");
?>