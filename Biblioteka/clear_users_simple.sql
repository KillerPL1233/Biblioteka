-- =============================================
-- Prostszy skrypt - tylko usuwa użytkowników (bez transakcji)
-- UWAGA: Może nie działać jeśli są powiązane dane w innych tabelach
-- =============================================

-- Usuń powiązane dane z tabel Identity
DELETE FROM AspNetUserTokens;
DELETE FROM AspNetUserLogins;
DELETE FROM AspNetUserClaims;
DELETE FROM AspNetUserRoles;

-- Usuń powiązane dane z tabel aplikacji
DELETE FROM Rentals;
DELETE FROM SearchHistories;

-- Usuń wszystkich użytkowników
DELETE FROM AspNetUsers;

