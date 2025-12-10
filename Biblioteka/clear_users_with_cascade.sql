-- =============================================
-- Skrypt z CASCADE DELETE (najbardziej agresywny)
-- Usuwa użytkowników i wszystkie powiązane dane
-- =============================================

USE LibraryDb;
GO

-- Wyłącz sprawdzanie kluczy obcych
ALTER TABLE AspNetUserTokens NOCHECK CONSTRAINT ALL;
ALTER TABLE AspNetUserLogins NOCHECK CONSTRAINT ALL;
ALTER TABLE AspNetUserClaims NOCHECK CONSTRAINT ALL;
ALTER TABLE AspNetUserRoles NOCHECK CONSTRAINT ALL;
ALTER TABLE Rentals NOCHECK CONSTRAINT ALL;
ALTER TABLE SearchHistories NOCHECK CONSTRAINT ALL;

-- Usuń wszystkie dane
DELETE FROM AspNetUserTokens;
DELETE FROM AspNetUserLogins;
DELETE FROM AspNetUserClaims;
DELETE FROM AspNetUserRoles;
DELETE FROM Rentals;
DELETE FROM SearchHistories;
DELETE FROM AspNetUsers;

-- Włącz z powrotem sprawdzanie kluczy obcych
ALTER TABLE AspNetUserTokens CHECK CONSTRAINT ALL;
ALTER TABLE AspNetUserLogins CHECK CONSTRAINT ALL;
ALTER TABLE AspNetUserClaims CHECK CONSTRAINT ALL;
ALTER TABLE AspNetUserRoles CHECK CONSTRAINT ALL;
ALTER TABLE Rentals CHECK CONSTRAINT ALL;
ALTER TABLE SearchHistories CHECK CONSTRAINT ALL;

GO

