-- phpMyAdmin SQL Dump
-- version 5.1.1deb5ubuntu1
-- https://www.phpmyadmin.net/
--
-- Servidor: localhost:3306
-- Tiempo de generación: 05-12-2026 a las 14:47:02
-- Versión del servidor: 8.0.46-0ubuntu0.22.04.5
-- Versión de PHP: 8.1.2-1ubuntu2.29

SET SQL_MODE = "NO_AUTO_VALUE_ON_ZERO";
START TRANSACTION;
SET time_zone = "+00:00";


/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!40101 SET NAMES utf8mb4 */;

--
-- Base de datos: `progra262chgrupo1_rotbound`
--

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `Characters`
--

CREATE TABLE `Characters` (
  `character_id` int NOT NULL,
  `user_id` int NOT NULL,
  `nickname` varchar(50) NOT NULL,
  `is_deleted` tinyint(1) NOT NULL DEFAULT '0',
  `save_json` text,
  `result` enum('active','win','lose') NOT NULL DEFAULT 'active',
  `score` int NOT NULL DEFAULT '0',
  `play_time` int NOT NULL DEFAULT '0',
  `zone_id` int DEFAULT NULL,
  `current_state` tinyint NOT NULL DEFAULT '0',
  `is_checkpoint_activated` tinyint(1) NOT NULL DEFAULT '0',
  `remaining_lives` tinyint NOT NULL DEFAULT '0',
  `base_vesania` tinyint NOT NULL DEFAULT '0',
  `total_deaths` int NOT NULL DEFAULT '0',
  `stat_vida` tinyint NOT NULL DEFAULT '1',
  `stat_stamina` tinyint NOT NULL DEFAULT '1',
  `stat_fuerza` tinyint NOT NULL DEFAULT '1',
  `stat_agilidad` tinyint NOT NULL DEFAULT '1',
  `pos_x` float DEFAULT NULL,
  `pos_y` float DEFAULT NULL,
  `pos_z` float DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

--
-- Volcado de datos para la tabla `Characters`
--

INSERT INTO `Characters` (`character_id`, `user_id`, `nickname`, `is_deleted`, `save_json`, `result`, `score`, `play_time`, `zone_id`, `current_state`, `is_checkpoint_activated`, `remaining_lives`, `base_vesania`, `total_deaths`, `stat_vida`, `stat_stamina`, `stat_fuerza`, `stat_agilidad`, `pos_x`, `pos_y`, `pos_z`) VALUES
(1, 2, 'Kgda', 0, NULL, 'lose', 4550, 917, 2, 0, 0, 0, 0, 0, 1, 1, 1, 1, 445.738, 6.08671, -130.874),
(2, 3, 'Wawez', 0, '{\"player\":{\"characterId\":2,\"slotIndex\":1,\"nickname\":\"Wawez\",\"currentScene\":\"Stage2_Catedral\",\"isCheckpointActivated\":true,\"remainingLives\":1,\"baseVesania\":2,\"totalDeaths\":2,\"playTimeSeconds\":625.5220947265625,\"statVida\":1,\"statStamina\":3,\"statFuerza\":5,\"statAgilidad\":1},\"world\":{\"stage1\":{\"stageSceneName\":\"Stage1_Bosque\",\"currentState\":4,\"unlockedFlags\":[\"ErrantesDerrotados\",\"PilaresRotos\"],\"triggeredEventIDs\":[\"Lithoselle_S0_B0_Lithoselle Seq_01_EntregaAnathema\"],\"stateKillRecords\":[{\"state\":1,\"tag\":\"ErranteBosque\",\"count\":2},{\"state\":1,\"tag\":\"Pillar\",\"count\":3}]},\"stage2\":{\"stageSceneName\":\"Stage2_Catedral\",\"currentState\":4,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[{\"state\":4,\"tag\":\"Custodio\",\"count\":9},{\"state\":4,\"tag\":\"Errante\",\"count\":5}]}},\"inventory\":{\"equippedArmorID\":\"\",\"equippedConsumableID\":\"\",\"equippedConsumableCount\":0,\"generalSlots\":[],\"armorSlots\":[]}}', 'active', 0, 626, 2, 4, 1, 1, 2, 2, 1, 3, 5, 1, NULL, NULL, NULL),
(3, 5, 'Mayhem', 0, '{\"player\":{\"characterId\":3,\"slotIndex\":0,\"nickname\":\"Mayhem\",\"currentScene\":\"Stage2_Catedral\",\"isCheckpointActivated\":true,\"remainingLives\":3,\"baseVesania\":0,\"totalDeaths\":0,\"playTimeSeconds\":251.64161682128907,\"statVida\":1,\"statStamina\":7,\"statFuerza\":1,\"statAgilidad\":1},\"world\":{\"stage1\":{\"stageSceneName\":\"Stage1_Bosque\",\"currentState\":4,\"unlockedFlags\":[\"ErrantesDerrotados\",\"PilaresRotos\"],\"triggeredEventIDs\":[\"Lithoselle_S0_B0_Lithoselle Seq_01_EntregaAnathema\"],\"stateKillRecords\":[{\"state\":1,\"tag\":\"Pillar\",\"count\":3},{\"state\":1,\"tag\":\"ErranteBosque\",\"count\":2}]},\"stage2\":{\"stageSceneName\":\"Stage2_Catedral\",\"currentState\":4,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]}},\"inventory\":{\"equippedArmorID\":\"\",\"equippedConsumableID\":\"\",\"equippedConsumableCount\":0,\"generalSlots\":[{\"slotIndex\":0,\"itemID\":\"1\",\"quantity\":1}],\"armorSlots\":[]}}', 'active', 0, 252, 2, 4, 1, 3, 0, 0, 1, 7, 1, 1, NULL, NULL, NULL),
(4, 5, 'Mayhem', 0, '{\"player\":{\"characterId\":4,\"slotIndex\":0,\"nickname\":\"Mayhem\",\"currentScene\":\"Stage1_Bosque\",\"isCheckpointActivated\":false,\"remainingLives\":0,\"baseVesania\":0,\"totalDeaths\":0,\"playTimeSeconds\":15.738396644592286,\"statVida\":2,\"statStamina\":3,\"statFuerza\":2,\"statAgilidad\":3},\"world\":{\"stage1\":{\"stageSceneName\":\"Stage1_Bosque\",\"currentState\":0,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]},\"stage2\":{\"stageSceneName\":\"Stage2_Catedral\",\"currentState\":0,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]}},\"inventory\":{\"equippedArmorID\":\"\",\"equippedConsumableID\":\"\",\"equippedConsumableCount\":0,\"generalSlots\":[],\"armorSlots\":[]}}', 'active', 0, 16, 1, 0, 0, 0, 0, 0, 2, 3, 2, 3, NULL, NULL, NULL),
(5, 5, 'Mayhem', 0, '{\"player\":{\"characterId\":5,\"slotIndex\":0,\"nickname\":\"Mayhem\",\"currentScene\":\"Stage1_Bosque\",\"isCheckpointActivated\":true,\"remainingLives\":3,\"baseVesania\":0,\"totalDeaths\":0,\"playTimeSeconds\":72.98139953613281,\"statVida\":1,\"statStamina\":4,\"statFuerza\":1,\"statAgilidad\":4},\"world\":{\"stage1\":{\"stageSceneName\":\"Stage1_Bosque\",\"currentState\":1,\"unlockedFlags\":[],\"triggeredEventIDs\":[\"Lithoselle_S0_B0_Lithoselle Seq_01_EntregaAnathema\"],\"stateKillRecords\":[]},\"stage2\":{\"stageSceneName\":\"Stage2_Catedral\",\"currentState\":1,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]}},\"inventory\":{\"equippedArmorID\":\"\",\"equippedConsumableID\":\"\",\"equippedConsumableCount\":0,\"generalSlots\":[],\"armorSlots\":[]}}', 'active', 0, 73, 1, 1, 1, 3, 0, 0, 1, 4, 1, 4, NULL, NULL, NULL),
(6, 2, 'Wasdasd', 0, '{\"player\":{\"characterId\":6,\"slotIndex\":1,\"nickname\":\"Wasdasd\",\"currentScene\":\"Stage2_Catedral\",\"isCheckpointActivated\":true,\"remainingLives\":2,\"baseVesania\":1,\"isPortalUnlocked\":false,\"totalDeaths\":1,\"playTimeSeconds\":205.57005310058595,\"statVida\":3,\"statStamina\":1,\"statFuerza\":1,\"statAgilidad\":5},\"world\":{\"stage1\":{\"stageSceneName\":\"Stage1_Bosque\",\"currentState\":4,\"unlockedFlags\":[\"ErrantesDerrotados\",\"PilaresRotos\"],\"triggeredEventIDs\":[\"Lithoselle_S0_B0_Lithoselle Seq_01_EntregaAnathema\"],\"stateKillRecords\":[{\"state\":1,\"tag\":\"Pillar\",\"count\":3},{\"state\":1,\"tag\":\"ErranteBosque\",\"count\":2}]},\"stage2\":{\"stageSceneName\":\"Stage2_Catedral\",\"currentState\":4,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]}},\"inventory\":{\"equippedArmorID\":\"\",\"equippedConsumableID\":\"1\",\"equippedConsumableCount\":1,\"generalSlots\":[],\"armorSlots\":[]}}', 'active', 0, 206, 2, 4, 1, 2, 1, 1, 3, 1, 1, 5, NULL, NULL, NULL),
(7, 8, 'Sky', 0, '{\"player\":{\"characterId\":7,\"slotIndex\":0,\"nickname\":\"Sky\",\"currentScene\":\"Stage1_Bosque\",\"isCheckpointActivated\":false,\"remainingLives\":0,\"baseVesania\":0,\"isPortalUnlocked\":false,\"totalDeaths\":0,\"playTimeSeconds\":11.61967658996582,\"statVida\":3,\"statStamina\":1,\"statFuerza\":4,\"statAgilidad\":1},\"world\":{\"stage1\":{\"stageSceneName\":\"Stage1_Bosque\",\"currentState\":0,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]},\"stage2\":{\"stageSceneName\":\"Stage2_Catedral\",\"currentState\":0,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]}},\"inventory\":{\"equippedArmorID\":\"\",\"equippedConsumableID\":\"\",\"equippedConsumableCount\":0,\"generalSlots\":[],\"armorSlots\":[]}}', 'active', 0, 12, 1, 0, 0, 0, 0, 0, 3, 1, 4, 1, NULL, NULL, NULL),
(8, 9, 'Diejanusskywalkerjk', 0, '{\"player\":{\"characterId\":8,\"slotIndex\":0,\"nickname\":\"Diejanusskywalkerjk\",\"currentScene\":\"Stage1_Bosque\",\"isCheckpointActivated\":false,\"remainingLives\":0,\"baseVesania\":0,\"isPortalUnlocked\":false,\"totalDeaths\":0,\"playTimeSeconds\":15.387483596801758,\"statVida\":2,\"statStamina\":2,\"statFuerza\":2,\"statAgilidad\":2},\"world\":{\"stage1\":{\"stageSceneName\":\"Stage1_Bosque\",\"currentState\":0,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]},\"stage2\":{\"stageSceneName\":\"Stage2_Catedral\",\"currentState\":0,\"unlockedFlags\":[],\"triggeredEventIDs\":[],\"stateKillRecords\":[]}},\"inventory\":{\"equippedArmorID\":\"\",\"equippedConsumableID\":\"\",\"equippedConsumableCount\":0,\"generalSlots\":[],\"armorSlots\":[]}}', 'active', 0, 15, 1, 0, 0, 0, 0, 0, 2, 2, 2, 2, NULL, NULL, NULL);

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `Save_Slots`
--

CREATE TABLE `Save_Slots` (
  `slot_id` int NOT NULL,
  `user_id` int NOT NULL,
  `slot_index` tinyint NOT NULL,
  `character_id` int DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

--
-- Volcado de datos para la tabla `Save_Slots`
--

INSERT INTO `Save_Slots` (`slot_id`, `user_id`, `slot_index`, `character_id`) VALUES
(1, 4, 2, NULL),
(2, 4, 1, NULL),
(3, 4, 0, NULL),
(4, 7, 2, NULL),
(5, 7, 1, NULL),
(6, 7, 0, NULL),
(7, 9, 2, NULL),
(8, 9, 1, NULL),
(9, 9, 0, 8),
(10, 8, 2, NULL),
(11, 8, 1, NULL),
(12, 8, 0, 7),
(13, 2, 2, NULL),
(14, 2, 1, NULL),
(15, 2, 0, 6),
(16, 6, 2, NULL),
(17, 6, 1, NULL),
(18, 6, 0, NULL),
(19, 5, 2, 5),
(20, 5, 1, 4),
(21, 5, 0, 3),
(22, 1, 2, NULL),
(23, 1, 1, NULL),
(24, 1, 0, NULL),
(25, 3, 2, NULL),
(26, 3, 1, NULL),
(27, 3, 0, 2);

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `Users`
--

CREATE TABLE `Users` (
  `user_id` int NOT NULL,
  `username` varchar(30) NOT NULL,
  `password_` varchar(255) NOT NULL,
  `is_tester` tinyint(1) NOT NULL DEFAULT '0'
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

--
-- Volcado de datos para la tabla `Users`
--

INSERT INTO `Users` (`user_id`, `username`, `password_`, `is_tester`) VALUES
(1, 'Wa', 'Wasa', 0),
(2, 'Leo', 'Wa', 0),
(3, 'Ysa', 'Wawawa', 0),
(4, 'Alexander', 'Sigordo', 1),
(5, 'Mayhem', 'Waza', 1),
(6, 'Leoa', 'Wa', 0),
(7, 'As', 'As', 0),
(8, 'Jeremias', 'Jeremias', 0),
(9, 'DieJanusSkywalkerkf', 'Abajo La Republiqueta', 0);

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `Zones`
--

CREATE TABLE `Zones` (
  `zone_id` int NOT NULL,
  `zone_name` varchar(50) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

--
-- Volcado de datos para la tabla `Zones`
--

INSERT INTO `Zones` (`zone_id`, `zone_name`) VALUES
(1, 'Stage1_Bosque'),
(2, 'Stage2_Catedral');

--
-- Índices para tablas volcadas
--

--
-- Indices de la tabla `Characters`
--
ALTER TABLE `Characters`
  ADD PRIMARY KEY (`character_id`),
  ADD KEY `fk_Characters_Users` (`user_id`),
  ADD KEY `fk_Characters_Zones` (`zone_id`);

--
-- Indices de la tabla `Save_Slots`
--
ALTER TABLE `Save_Slots`
  ADD PRIMARY KEY (`slot_id`),
  ADD UNIQUE KEY `uq_user_slot` (`user_id`,`slot_index`),
  ADD KEY `fk_Slots_Characters` (`character_id`);

--
-- Indices de la tabla `Users`
--
ALTER TABLE `Users`
  ADD PRIMARY KEY (`user_id`),
  ADD UNIQUE KEY `username` (`username`);

--
-- Indices de la tabla `Zones`
--
ALTER TABLE `Zones`
  ADD PRIMARY KEY (`zone_id`),
  ADD UNIQUE KEY `zone_name` (`zone_name`);

--
-- AUTO_INCREMENT de las tablas volcadas
--

--
-- AUTO_INCREMENT de la tabla `Characters`
--
ALTER TABLE `Characters`
  MODIFY `character_id` int NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=9;

--
-- AUTO_INCREMENT de la tabla `Save_Slots`
--
ALTER TABLE `Save_Slots`
  MODIFY `slot_id` int NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=32;

--
-- AUTO_INCREMENT de la tabla `Users`
--
ALTER TABLE `Users`
  MODIFY `user_id` int NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=10;

--
-- AUTO_INCREMENT de la tabla `Zones`
--
ALTER TABLE `Zones`
  MODIFY `zone_id` int NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=3;

--
-- Restricciones para tablas volcadas
--

--
-- Filtros para la tabla `Characters`
--
ALTER TABLE `Characters`
  ADD CONSTRAINT `fk_Characters_Users` FOREIGN KEY (`user_id`) REFERENCES `Users` (`user_id`) ON DELETE CASCADE,
  ADD CONSTRAINT `fk_Characters_Zones` FOREIGN KEY (`zone_id`) REFERENCES `Zones` (`zone_id`);

--
-- Filtros para la tabla `Save_Slots`
--
ALTER TABLE `Save_Slots`
  ADD CONSTRAINT `fk_Slots_Characters` FOREIGN KEY (`character_id`) REFERENCES `Characters` (`character_id`) ON DELETE SET NULL,
  ADD CONSTRAINT `fk_Slots_Users` FOREIGN KEY (`user_id`) REFERENCES `Users` (`user_id`) ON DELETE CASCADE;
COMMIT;

/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
