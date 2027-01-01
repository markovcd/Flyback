-- Counts the times a default's file was replaced, so a copy kept by the editor is known to be an earlier one.
-- The defaults start at 1: a copy kept before this was counted is fetched once more.
ALTER TABLE presets ADD COLUMN file_rev INTEGER NOT NULL DEFAULT 0;
UPDATE presets SET file_rev = 1 WHERE id IN (SELECT preset_id FROM defaults);
