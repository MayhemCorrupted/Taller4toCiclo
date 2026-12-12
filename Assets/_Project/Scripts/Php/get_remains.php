<?php
include("connection.php");

$zone_name = $_POST['zone_name'];

$sql = "SELECT Characters.nickname, Characters.pos_x, Characters.pos_y, Characters.pos_z
FROM Characters
JOIN Zones ON Characters.zone_id = Zones.zone_id
WHERE Characters.result = 'lose' AND Zones.zone_name = ? AND Characters.is_deleted = 0 AND Characters.pos_x IS NOT NULL;";

$query = $mysqli->prepare($sql);
$query->bind_param("s", $zone_name);
$query->execute();
$result = $query->get_result();

$list = array();
while ($row = $result->fetch_assoc()) {
    $row['pos_x'] = floatval($row['pos_x']);
    $row['pos_y'] = floatval($row['pos_y']);
    $row['pos_z'] = floatval($row['pos_z']);
    $list[] = $row;
}

echo json_encode(array("remains" => $list));

$query->close();
$mysqli->close();
?>