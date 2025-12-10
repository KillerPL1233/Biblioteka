-- =============================================
-- Skrypt do wyczyszczenia wszystkich użytkowników z bazy danych
-- UWAGA: To usunie WSZYSTKICH użytkowników, włącznie z administratorem!
-- Po wykonaniu tego skryptu, uruchom ponownie aplikację, aby utworzyć konto admina.
-- =============================================

USE LibraryDb;
GO

-- Wyłącz sprawdzanie kluczy obcych (tymczasowo)
SET NOCOUNT ON;

BEGIN TRANSACTION;

BEGIN TRY
    -- 1. Usuń powiązane dane z tabel aplikacji (które mają klucze obce do AspNetUsers)
    DELETE FROM Rentals;
    DELETE FROM SearchHistories;
    
    -- 2. Usuń powiązane dane z tabel Identity (w odpowiedniej kolejności)
    DELETE FROM AspNetUserTokens;
    DELETE FROM AspNetUserLogins;
    DELETE FROM AspNetUserClaims;
    DELETE FROM AspNetUserRoles;
    
    -- 3. Usuń wszystkich użytkowników
    DELETE FROM AspNetUsers;
    
    -- 4. Opcjonalnie: wyczyść role (odkomentuj jeśli chcesz też usunąć role)
    -- DELETE FROM AspNetRoleClaims;
    -- DELETE FROM AspNetRoles;
    
    COMMIT TRANSACTION;
    PRINT 'Wszyscy użytkownicy zostali usunięci pomyślnie.';
END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION;
    PRINT 'Błąd podczas usuwania użytkowników:';
    PRINT ERROR_MESSAGE();
END CATCH;

SET NOCOUNT OFF;
GO

