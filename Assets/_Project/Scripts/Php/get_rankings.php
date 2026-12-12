<?php
include("connection.php");

$sql_conventional = "SELECT Users.username, Characters.nickname, Characters.result, Characters.score, Characters.play_time
FROM Characters
JOIN Users ON Characters.user_id = Users.user_id
WHERE Characters.result IN ('win', 'lose') AND Users.is_tester = 0 AND Characters.is_deleted = 0
ORDER BY Characters.score DESC, Characters.play_time ASC;";

$query_conventional = $mysqli->prepare($sql_conventional);
$query_conventional->execute();
$res_conventional = $query_conventional->get_result();

$conventional = array();
while ($row = $res_conventional->fetch_assoc()) {
    $row['score'] = intval($row['score']);
    $row['play_time'] = intval($row['play_time']);
    $conventional[] = $row;
}
$query_conventional->close();

$sql_testers = "SELECT Users.username, Characters.nickname, Characters.result, Characters.score, Characters.play_time
FROM Characters
JOIN Users ON Characters.user_id = Users.user_id
WHERE Characters.result IN ('win', 'lose') AND Users.is_tester = 1 AND Characters.is_deleted = 0
ORDER BY Characters.score DESC, Characters.play_time ASC;";

$query_testers = $mysqli->prepare($sql_testers);
$query_testers->execute();
$res_testers = $query_testers->get_result();

$testers = array();
while ($row = $res_testers->fetch_assoc()) {
    $row['score'] = intval($row['score']);
    $row['play_time'] = intval($row['play_time']);
    $testers[] = $row;
}
$query_testers->close();

echo json_encode(array(
    "conventional" => $conventional,
    "testers" => $testers
));

$mysqli->close();
?>