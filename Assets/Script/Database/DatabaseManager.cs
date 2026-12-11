using SQLite;
using UnityEngine;
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine.SceneManagement;

[System.Serializable]
public class GameCompletionResults
{
    public int pre_test_score;
    public int post_test_score;
    public int correct_decision_count;
    public int total_decision_count;
    public double total_response_time_seconds;
    public double progress_percent;
    public double total_play_time_seconds;
}

public class DatabaseManager : MonoBehaviour
{
    public const int MaximumNicknameLength = 5;

    public static DatabaseManager Instance { get; private set; }

    private SQLiteConnection db;

    private string databasePath;

    private const string DatabaseFileName = "rethink.db";
    private const double PlayTimeSaveIntervalSeconds = 10d;
    private const string ChecklistTaskObjectiveId = "checklist-review";
    private const string PreviousChecklistTaskObjectiveId = "email-introduction";
    private const string ScenarioTaskObjectiveId = "email-task-started";
    private const string PreviousScenarioTaskObjectiveId = "email-threat-detection";
    private const string ScenarioCompletionObjectiveId = "email-task-completed";
    private const string ScenarioCompletionScenarioId = "email-scenario";
    private const string MessageTaskStartedObjectiveId = "message-task-started";
    private const string ChecklistFinalReviewObjectiveId = "checklist-final-review";
    private const int PhoneCallScenarioCompletionScenarioId = 3;
    private const string SchemaV3ScenarioCompletionScenarioId = "email-security";
    private const string LegacyChecklistTaskObjectiveId = "explore-workspace";
    private const string LegacyScenarioTaskObjectiveId = "message-safety-mission";
    private const string LegacyScenarioCompletionObjectiveId = "message-safety-completed";
    private const string LegacyScenarioCompletionScenarioId = "message-safety-001";
    private const string InitialProfileCheckpointId = "profile-created";
    private const string LegacyInitialProfileCheckpointId = "START";
    private const string GameStatePreferencePrefix = "GameState.";
    private const string TutorialCompletedStateName = "TutorialCompleted";
    private const string CutsceneCompletedStateName = "CutsceneCompleted";
    private const string PreTestFreshStartResetV1StateName = "PreTestFreshStartResetV1";
    private const string PreTestToastShownStateName = "PreTestToastShown";
    private const string TutorialToastShownStateName = "TutorialToastShown";
    private const string MigrationTestFilePrefix = "simulation_game_migration_test_";
    private const string MigrationBackupFileSuffix = ".pre_profile_state_migration.bak";
    private const string AssessmentDraftPreferencePrefix = "AssessmentDraft.PRE_TEST.";
    private const string PostTestDraftPreferencePrefix = "AssessmentDraft.POST_TEST.v1.";
    private const string PostTestCheckpointId = "quickcheck-posttest";
    private const string AssessmentStorageBackupFileSuffix = ".pre_assessment_storage_migration.bak";
    private const string AssessmentSummaryBackupFileSuffix = ".pre_assessment_summary_migration.bak";
    private const string DatabaseSchemaMigrationBackupSuffix = ".pre_database_schema_v1.bak";
    private const string ObjectiveNotificationMigrationBackupSuffix = ".pre_objective_notification_playerprefs_v2.bak";
    private const string ScenarioRenameMigrationBackupSuffix = ".pre_email_scenario_rename_v3.bak";
    private const string CanonicalScenarioMigrationBackupSuffix = ".pre_email_scenario_rename_v5.bak";
    private const string ObjectiveNotificationPreferencePrefix = "ObjectiveNotification.";
    private const string ObjectiveNotificationIndexPreferencePrefix = "ObjectiveNotification.Index.";
    private const int SchemaV1 = 1;
    private const int SchemaV2 = 2;
    private const int SchemaV3 = 3;
    private const int SchemaV4 = 4;
    private const int CurrentSchemaVersion = 5;
    private const string ProfileRunGenerationPreferencePrefix = "ProfileRun.Generation.";
    private const string ProfileRunActivePreferencePrefix = "ProfileRun.Active.";
    private const string ScenarioEmailReadPreferencePrefix = "ScenarioEmail.Read.";
    private const string MessageWorkItemReadPreferencePrefix = "MessageWorkItem.Read.";
    private const string MessageScenarioStartUtcTicksPreferencePrefix = "MessageScenario.StartUtcTicks.";
    private const string MessageScenarioPendingOutcomePreferencePrefix = "MessageScenario.PendingOutcome.";
    private const string MessageScenarioResponseTimeMillisecondsPreferencePrefix = "MessageScenario.ResponseTimeMs.";
    private const string MessageScenarioFileDownloadedPreferencePrefix = "MessageScenario.FileDownloaded.";
    private const string MessageScenarioFeedbackDismissedPreferencePrefix = "MessageScenario.FeedbackDismissed.";
    private const string PhoneCallScenarioStartUtcTicksPreferencePrefix = "PhoneCallScenario.StartUtcTicks.";
    private const string PhoneCallScenarioPendingOutcomePreferencePrefix = "PhoneCallScenario.PendingOutcome.";
    private const string PhoneCallScenarioResponseTimeMillisecondsPreferencePrefix = "PhoneCallScenario.ResponseTimeMs.";
    private const string PhoneCallScenarioFeedbackDismissedPreferencePrefix = "PhoneCallScenario.FeedbackDismissed.";
    private const string EmailScenarioFeedbackDismissedPreferencePrefix = "EmailScenario.FeedbackDismissed.";
    private const string ScenarioHintPreferencePrefix = "ScenarioHint.Remaining.";
    private const string HintIntroductionCompletedPreferencePrefix = "HintIntroduction.Completed.";
    private const string HintIntroductionSeenSessionPreferencePrefix = "HintIntroduction.SeenSession.";
    private const int PreTestQuestionCount = 10;
    private const int PostTestQuestionCount = 10;
    private const int PostTestOptionCount = 4;

    private static readonly GameStateMigrationDefinition[] GameStateMigrationDefinitions =
    {
        new GameStateMigrationDefinition("desktop_tutorial_completed", TutorialCompletedStateName),
        new GameStateMigrationDefinition("intro_cutscene_completed", CutsceneCompletedStateName),
        new GameStateMigrationDefinition("pre_test_fresh_start_reset_v1", PreTestFreshStartResetV1StateName),
        new GameStateMigrationDefinition("post_tutorial_save_toast_shown", PreTestToastShownStateName),
        new GameStateMigrationDefinition("desktop_tutorial_save_toast_shown", TutorialToastShownStateName)
    };

    private double pendingPlayTimeSeconds;
    private float playTimeSaveElapsedSeconds;
    private bool isTrackingPlayTime;
    private bool useObjectiveNotificationPlayerPrefs;
    private bool isEmailRenameMigrationComplete;
    private bool isCanonicalEmailScenarioMigrationComplete;

    // Current player/run information. Run IDs are profile-scoped PlayerPrefs generations, not database session IDs.
    public int CurrentUserId { get; private set; }
    public int CurrentRunId { get; private set; }


    public string CurrentNickname { get; private set; }

    public bool IsDatabaseReady { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        InitializeDatabase();
    }

    private void Update()
    {
        if (!isTrackingPlayTime || CurrentUserId <= 0)
        {
            return;
        }

        pendingPlayTimeSeconds += Time.unscaledDeltaTime;
        playTimeSaveElapsedSeconds += Time.unscaledDeltaTime;

        if (playTimeSaveElapsedSeconds >= PlayTimeSaveIntervalSeconds)
        {
            playTimeSaveElapsedSeconds = 0f;
            FlushPlayTime();
        }
    }

    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
        {
            FlushPlayTime();
        }
    }

    /// <summary>
    /// Stops play-time accumulation and persists any unsaved time for the active profile.
    /// </summary>
    public void StopPlayTimeTracking()
    {
        FlushPlayTime();
        isTrackingPlayTime = false;
    }

    private void OnApplicationQuit()
    {
        StopPlayTimeTracking();
        CloseCurrentProfileRun();
        CloseDatabase();
    }

    private void InitializeDatabase()
    {
        try
        {
            databasePath = Path.Combine(
                Application.persistentDataPath,
                DatabaseFileName
            );

            Debug.Log("Database path: " + databasePath);

            db = new SQLiteConnection(databasePath);
            db.Execute("PRAGMA foreign_keys = ON;");

            List<TableColumn> userColumns = GetUsersTableColumns(db);
            if (userColumns.Count > 0 && !IsUsersTableSchemaCurrent(db, userColumns))
            {
                string usersBackupPath = CreatePreMigrationDatabaseBackup();
                if (string.IsNullOrEmpty(usersBackupPath) || !TestUsersMigrationOnDatabaseCopy(usersBackupPath))
                {
                    throw new InvalidOperationException(
                        "The users-table migration did not pass its disposable-copy preflight. The live database was not changed."
                    );
                }

                if (!MigrateLegacyUserGameStateToPlayerPrefs())
                {
                    throw new InvalidOperationException(
                        "Player-state migration is incomplete or has unresolved conflicts. The legacy users table was retained."
                    );
                }

                if (!MigrateUsersToProfileSchema())
                {
                    RestoreDatabaseFromBackup(usersBackupPath);
                    throw new InvalidOperationException(
                        "The users table could not be migrated safely. The database was restored from its pre-migration backup."
                    );
                }
            }

            CreateUsersTable();
            if (db.ExecuteScalar<int>("PRAGMA user_version;") < SchemaV2)
            {
                CreateObjectiveNotificationStateTable();
                EnsureObjectiveNotificationAnnouncedColumn();
            }

            MigrateDatabaseSchemaV1();
            CreateTables();
            EnsureExistingProfileCheckpoints();

            int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
            if (schemaVersion >= SchemaV2 && !DoesTableExist(db, "objective_notification_state"))
            {
                useObjectiveNotificationPlayerPrefs = true;
            }
            else if (schemaVersion < SchemaV2)
            {
                useObjectiveNotificationPlayerPrefs = false;
                TryMigrateObjectiveNotificationStateToPlayerPrefsV2();
            }

            schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
            if (schemaVersion >= SchemaV2)
            {
                MigrateDatabaseSchemaV3();
            }

            MigrateDatabaseSchemaV4();
            MigrateDatabaseSchemaV5();

            if (!IsUsersTableSchemaCurrent(db, GetUsersTableColumns(db)))
            {
                throw new InvalidOperationException(
                    "The users table does not match the required five-column active-profile schema."
                );
            }

            IsDatabaseReady = true;
            Debug.Log("Database initialized successfully!");
        }
        catch (Exception ex)
        {
            IsDatabaseReady = false;
            Debug.LogError("Database initialization failed:\n" + ex);
        }
    }

    private void CreateTables()
    {
        CreateUsersTable();
        CreateScenariosTable();
        CreateProgressTable();
        CreateScenarioActionsTable();
        CreateScenarioCompletionsTable();
        MigrateAssessmentStorage();

        Debug.Log("Retained database tables created successfully.");
    }
    private void MigrateDatabaseSchemaV1()
    {
        int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
        if (schemaVersion >= SchemaV1)
        {
            ValidateRetainedSchemaV1();
            return;
        }

        string backupPath = CreatePreMigrationDatabaseBackup(DatabaseSchemaMigrationBackupSuffix);
        if (string.IsNullOrEmpty(backupPath))
        {
            throw new InvalidOperationException("Could not create a pre-schema-migration backup; the database was not changed.");
        }
        if (!TestDatabaseSchemaV1MigrationOnDatabaseCopy(backupPath))
        {
            throw new InvalidOperationException(
                "The schema-versioned migration preflight failed on a disposable backup copy. The live database was not changed."
            );
        }

        ValidateAndMigrateLegacyScenarioEmailPrefs(true);
        MigrateLegacyHintStateBeforeRemovingSessionIds();
        try
        {
            ApplyDatabaseSchemaV1Migration();
            ValidateRetainedSchemaV1();
        }
        catch (Exception migrationException)
        {
            RestoreDatabaseFromBackup(backupPath);
            throw new InvalidOperationException(
                "The schema migration failed and the live database was restored from its verified pre-migration backup.",
                migrationException);
        }

        Debug.Log("Database schema migration v1 completed. Verified backup retained at " + backupPath);
    }

    private void MigrateDatabaseSchemaV3()
    {
        int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
        if (schemaVersion >= SchemaV3)
        {
            isEmailRenameMigrationComplete = false;
            if (TryMigrateEmailRenamePlayerPrefs())
            {
                isEmailRenameMigrationComplete = true;
                CleanupEmailRenamePlayerPrefs();
            }
            return;
        }
        if (schemaVersion != SchemaV2)
        {
            isEmailRenameMigrationComplete = false;
            Debug.LogError("Email scenario rename migration requires schema version 2 or 3; found " + schemaVersion + ".");
            return;
        }

        string backupPath = null;
        try
        {
            backupPath = CreatePreMigrationDatabaseBackup(ScenarioRenameMigrationBackupSuffix);
            if (string.IsNullOrEmpty(backupPath) || !TestDatabaseSchemaV3MigrationOnDatabaseCopy(backupPath))
            {
                Debug.LogError("The schema-v3 migration preflight failed; the live database and legacy preferences were retained.");
                return;
            }
            if (!TryMigrateEmailRenamePlayerPrefs())
            {
                Debug.LogError("Email scenario rename preferences did not verify; schema version 2 remains authoritative.");
                return;
            }
            try
            {
                ApplyDatabaseSchemaV3Migration();
            }
            catch (Exception migrationException)
            {
                RestoreDatabaseFromBackup(backupPath);
                throw new InvalidOperationException("The schema-v3 migration failed and the database was restored from its verified backup.", migrationException);
            }
            isEmailRenameMigrationComplete = true;
            CleanupEmailRenamePlayerPrefs();
            Debug.Log("Database schema migration v3 completed. Verified backup retained at " + backupPath);
        }
        catch (Exception ex)
        {
            isEmailRenameMigrationComplete = false;
            Debug.LogError("Database schema migration v3 did not complete; old and new preference aliases remain available:\n" + ex);
        }
    }

    private bool TestDatabaseSchemaV3MigrationOnDatabaseCopy(string backupPath)
    {
        string testCopyPath = Path.Combine(Application.persistentDataPath,
            MigrationTestFilePrefix + Guid.NewGuid().ToString("N") + ".schema_v3.db");
        SQLiteConnection liveConnection = db;
        SQLiteConnection testConnection = null;
        try
        {
            File.Copy(backupPath, testCopyPath, false);
            testConnection = new SQLiteConnection(testCopyPath);
            testConnection.Execute("PRAGMA foreign_keys = ON;");
            db = testConnection;
            if (db.ExecuteScalar<int>("PRAGMA user_version;") != SchemaV2 ||
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios WHERE scenario_id = 1 AND scenario_name = 'Email Scenario' AND scenario_type = 'Email';") != 1)
            {
                throw new InvalidOperationException("The disposable database does not contain the exact schema-v2 Email catalog row.");
            }
            string scenarioResultSummary = GetScenarioResultRowSummary();
            ApplyDatabaseSchemaV3Migration();
            if (db.ExecuteScalar<int>("PRAGMA user_version;") != SchemaV3 ||
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios WHERE scenario_id = 1 AND scenario_name = 'Email Security Scenario' AND scenario_type = 'Email';") != 1 ||
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM progress WHERE checkpoint = ?;", LegacyScenarioCompletionScenarioId) != 0 ||
                GetScenarioResultRowSummary() != scenarioResultSummary)
            {
                Debug.LogError("The disposable schema-v3 migration copy failed its retained-data verification.");
                return false;
            }
            Debug.Log("Disposable schema-v3 migration preflight passed; integer scenario result rows were unchanged.");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Disposable schema-v3 migration preflight failed:\n" + ex);
            return false;
        }
        finally
        {
            if (testConnection != null) testConnection.Close();
            db = liveConnection;
            DeleteDatabaseFileAndSidecars(testCopyPath);
        }
    }

    private void ApplyDatabaseSchemaV3Migration()
    {
        db.RunInTransaction(() =>
        {
            if (db.ExecuteScalar<int>("PRAGMA user_version;") != SchemaV2 ||
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios WHERE scenario_id = 1 AND scenario_name = 'Email Scenario' AND scenario_type = 'Email';") != 1)
            {
                throw new InvalidOperationException("The migration source is not the expected schema-v2 Email catalog.");
            }
            db.Execute("UPDATE progress SET checkpoint = ? WHERE checkpoint = ?;",
                SchemaV3ScenarioCompletionScenarioId, LegacyScenarioCompletionScenarioId);
            if (db.Execute("UPDATE scenarios SET scenario_name = 'Email Security Scenario' WHERE scenario_id = 1 AND scenario_name = 'Email Scenario' AND scenario_type = 'Email';") != 1)
            {
                throw new InvalidOperationException("The schema-v2 Email catalog row was not renamed exactly once.");
            }
            List<ForeignKeyCheckRecord> violations = db.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
            if (violations.Count > 0)
            {
                throw new InvalidOperationException("The schema-v3 migration produced " + violations.Count + " foreign-key violation(s).");
            }
            db.Execute("PRAGMA user_version = " + SchemaV3 + ";");
            ValidateRetainedSchemaV1();
        });
    }

    private void MigrateDatabaseSchemaV4()
    {
        int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
        if (schemaVersion == SchemaV4 || schemaVersion == CurrentSchemaVersion)
        {
            if (!IsUsersTableSchemaCurrent(db, GetUsersTableColumns(db)))
            {
                throw new InvalidOperationException("The schema-v4 database has an invalid users table.");
            }
            return;
        }
        if (schemaVersion != SchemaV3)
        {
            throw new InvalidOperationException(
                "The active-profile schema migration requires schema version 3; found " + schemaVersion + "."
            );
        }
        if (!IsUsersTableSchemaCurrent(db, GetUsersTableColumns(db)))
        {
            throw new InvalidOperationException("The users table must be migrated before applying schema version 4.");
        }

        string backupPath = CreatePreMigrationDatabaseBackup(".pre_database_schema_v4.bak");
        if (string.IsNullOrEmpty(backupPath) || !TestDatabaseSchemaV4MigrationOnDatabaseCopy(backupPath))
        {
            throw new InvalidOperationException(
                "The schema-v4 migration preflight failed on a disposable backup copy. The live database was not changed."
            );
        }

        try
        {
            ApplyDatabaseSchemaV4Migration();
        }
        catch (Exception migrationException)
        {
            RestoreDatabaseFromBackup(backupPath);
            throw new InvalidOperationException(
                "The schema-v4 migration failed and the live database was restored from its verified backup.",
                migrationException);
        }
        Debug.Log("Database schema migration v4 completed. Verified backup retained at " + backupPath);
    }

    private bool TestDatabaseSchemaV4MigrationOnDatabaseCopy(string backupPath)
    {
        string testCopyPath = Path.Combine(Application.persistentDataPath,
            MigrationTestFilePrefix + Guid.NewGuid().ToString("N") + ".schema_v4.db");
        SQLiteConnection liveConnection = db;
        SQLiteConnection testConnection = null;
        try
        {
            File.Copy(backupPath, testCopyPath, false);
            testConnection = new SQLiteConnection(testCopyPath);
            testConnection.Execute("PRAGMA foreign_keys = ON;");
            db = testConnection;
            Dictionary<string, long> originalRowCounts = GetDatabaseTableRowCounts(db);
            List<string> originalForeignKeyDefinitions = GetForeignKeyDefinitions(db);
            ApplyDatabaseSchemaV4Migration();
            if (db.ExecuteScalar<int>("PRAGMA user_version;") != SchemaV4 ||
                !IsUsersTableSchemaCurrent(db, GetUsersTableColumns(db)) ||
                !AreTableRowCountsEqual(originalRowCounts, GetDatabaseTableRowCounts(db)) ||
                !AreForeignKeyDefinitionsIntact(db, originalForeignKeyDefinitions))
            {
                Debug.LogError("The disposable schema-v4 migration copy failed its schema or retained-data verification.");
                return false;
            }
            List<ForeignKeyCheckRecord> violations = db.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
            if (violations.Count > 0)
            {
                Debug.LogError("The disposable schema-v4 migration copy has " + violations.Count + " foreign-key violation(s).");
                return false;
            }
            Debug.Log("Disposable schema-v4 migration preflight passed; profile data, row counts, and foreign keys were unchanged.");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Disposable schema-v4 migration preflight failed:\n" + ex);
            return false;
        }
        finally
        {
            if (testConnection != null) testConnection.Close();
            db = liveConnection;
            DeleteDatabaseFileAndSidecars(testCopyPath);
        }
    }

    private void ApplyDatabaseSchemaV4Migration()
    {
        db.RunInTransaction(() =>
        {
            if (db.ExecuteScalar<int>("PRAGMA user_version;") != SchemaV3 ||
                !IsUsersTableSchemaCurrent(db, GetUsersTableColumns(db)))
            {
                throw new InvalidOperationException("The migration source is not a schema-v3 database with the active-profile users schema.");
            }
            List<ForeignKeyCheckRecord> violations = db.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
            if (violations.Count > 0)
            {
                throw new InvalidOperationException("The schema-v4 migration source has " + violations.Count + " foreign-key violation(s).");
            }
            db.Execute("PRAGMA user_version = " + SchemaV4 + ";");
        });
    }

    private void MigrateDatabaseSchemaV5()
    {
        isCanonicalEmailScenarioMigrationComplete = false;
        int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
        if (schemaVersion == CurrentSchemaVersion)
        {
            if (!TryMigrateCanonicalEmailScenarioPlayerPrefsV5())
            {
                throw new InvalidOperationException("Canonical Email Scenario preferences could not be verified; legacy preference aliases were retained.");
            }
            isCanonicalEmailScenarioMigrationComplete = true;
            CleanupCanonicalEmailScenarioPlayerPrefsV5();
            return;
        }
        if (schemaVersion != SchemaV4)
        {
            throw new InvalidOperationException(
                "The canonical Email Scenario migration requires schema version 4; found " + schemaVersion + "."
            );
        }

        string backupPath = CreatePreMigrationDatabaseBackup(CanonicalScenarioMigrationBackupSuffix);
        if (string.IsNullOrEmpty(backupPath) || !TestDatabaseSchemaV5MigrationOnDatabaseCopy(backupPath))
        {
            throw new InvalidOperationException(
                "The schema-v5 migration preflight failed on a disposable backup copy. The live database and legacy preferences were not changed."
            );
        }
        if (!TryMigrateCanonicalEmailScenarioPlayerPrefsV5())
        {
            throw new InvalidOperationException("Canonical Email Scenario preferences did not verify; schema version 4 remains authoritative.");
        }

        isCanonicalEmailScenarioMigrationComplete = false;
        try
        {
            ApplyDatabaseSchemaV5Migration();
        }
        catch (Exception migrationException)
        {
            RestoreDatabaseFromBackup(backupPath);
            throw new InvalidOperationException(
                "The schema-v5 migration failed and the database was restored from its verified pre-migration backup.",
                migrationException);
        }

        isCanonicalEmailScenarioMigrationComplete = true;
        CleanupCanonicalEmailScenarioPlayerPrefsV5();
        Debug.Log("Database schema migration v5 completed. Verified backup retained at " + backupPath);
    }

    private bool TestDatabaseSchemaV5MigrationOnDatabaseCopy(string backupPath)
    {
        string testCopyPath = Path.Combine(Application.persistentDataPath,
            MigrationTestFilePrefix + Guid.NewGuid().ToString("N") + ".schema_v5.db");
        SQLiteConnection liveConnection = db;
        SQLiteConnection testConnection = null;
        try
        {
            File.Copy(backupPath, testCopyPath, false);
            testConnection = new SQLiteConnection(testCopyPath);
            testConnection.Execute("PRAGMA foreign_keys = ON;");
            db = testConnection;
            Dictionary<string, long> originalRowCounts = GetDatabaseTableRowCounts(db);
            List<string> originalForeignKeyDefinitions = GetForeignKeyDefinitions(db);
            List<ScenarioActionPreservationRecord> originalActions = ReadScenarioActionPreservationRows();
            List<ScenarioCompletionPreservationRecord> originalCompletions = ReadScenarioCompletionPreservationRows();
            ApplyDatabaseSchemaV5Migration();
            if (db.ExecuteScalar<int>("PRAGMA user_version;") != CurrentSchemaVersion ||
                !IsUsersTableSchemaCurrent(db, GetUsersTableColumns(db)) ||
                !AreTableRowCountsEqual(originalRowCounts, GetDatabaseTableRowCounts(db)) ||
                !AreForeignKeyDefinitionsIntact(db, originalForeignKeyDefinitions) ||
                !AreScenarioActionRowsEqual(originalActions, ReadScenarioActionPreservationRows()) ||
                !AreScenarioCompletionRowsEqual(originalCompletions, ReadScenarioCompletionPreservationRows()))
            {
                Debug.LogError("The disposable schema-v5 migration copy failed its schema or retained-data verification.");
                return false;
            }
            List<ForeignKeyCheckRecord> violations = db.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
            if (violations.Count > 0)
            {
                Debug.LogError("The disposable schema-v5 migration copy has " + violations.Count + " foreign-key violation(s).");
                return false;
            }
            Debug.Log("Disposable schema-v5 migration preflight passed; scenario result rows, profile data, row counts, and foreign keys were unchanged.");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Disposable schema-v5 migration preflight failed:\n" + ex);
            return false;
        }
        finally
        {
            if (testConnection != null) testConnection.Close();
            db = liveConnection;
            DeleteDatabaseFileAndSidecars(testCopyPath);
        }
    }

    private void ApplyDatabaseSchemaV5Migration()
    {
        db.RunInTransaction(() =>
        {
            if (db.ExecuteScalar<int>("PRAGMA user_version;") != SchemaV4 ||
                !IsUsersTableSchemaCurrent(db, GetUsersTableColumns(db)))
            {
                throw new InvalidOperationException("The migration source is not a schema-v4 database with the active-profile users schema.");
            }

            List<ScenarioCatalogMigrationRecord> scenariosBefore = ReadScenarioCatalogRowsForV5();
            List<LegacyProgressMigrationRecord> progressBefore = ReadLegacyProgressMigrationRecords();
            List<ScenarioActionPreservationRecord> actionsBefore = ReadScenarioActionPreservationRows();
            List<ScenarioCompletionPreservationRecord> completionsBefore = ReadScenarioCompletionPreservationRows();
            int expectedCheckpointUpdates = 0;
            foreach (LegacyProgressMigrationRecord progress in progressBefore)
            {
                if (progress.checkpoint == SchemaV3ScenarioCompletionScenarioId) expectedCheckpointUpdates++;
            }

            int updatedCheckpoints = db.Execute(
                "UPDATE progress SET checkpoint = ? WHERE checkpoint = ?;",
                ScenarioCompletionScenarioId,
                SchemaV3ScenarioCompletionScenarioId);
            if (updatedCheckpoints != expectedCheckpointUpdates)
            {
                throw new InvalidOperationException("The schema-v5 migration did not update the expected Email checkpoint count.");
            }
            if (db.Execute(
                    "UPDATE scenarios SET scenario_name = 'Email Scenario' WHERE scenario_id = 1 AND scenario_name = 'Email Security Scenario' AND scenario_type = 'Email';") != 1)
            {
                throw new InvalidOperationException("The schema-v4 Email catalog row was not renamed exactly once.");
            }

            VerifySchemaV5ProgressMigration(progressBefore);
            VerifySchemaV5ScenarioCatalogMigration(scenariosBefore);
            if (!AreScenarioActionRowsEqual(actionsBefore, ReadScenarioActionPreservationRows()) ||
                !AreScenarioCompletionRowsEqual(completionsBefore, ReadScenarioCompletionPreservationRows()))
            {
                throw new InvalidOperationException("The schema-v5 migration changed scenario action or completion rows.");
            }

            List<ForeignKeyCheckRecord> violations = db.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
            if (violations.Count > 0)
            {
                throw new InvalidOperationException("The schema-v5 migration produced " + violations.Count + " foreign-key violation(s).");
            }
            db.Execute("PRAGMA user_version = " + CurrentSchemaVersion + ";");
            ValidateRetainedSchemaV1();
        });
    }

    private void VerifySchemaV5ProgressMigration(List<LegacyProgressMigrationRecord> before)
    {
        List<LegacyProgressMigrationRecord> after = ReadLegacyProgressMigrationRecords();
        if (before.Count != after.Count)
        {
            throw new InvalidOperationException("The schema-v5 migration changed the number of progress rows.");
        }
        for (int index = 0; index < before.Count; index++)
        {
            LegacyProgressMigrationRecord expected = before[index];
            LegacyProgressMigrationRecord actual = after[index];
            string expectedCheckpoint = expected.checkpoint == SchemaV3ScenarioCompletionScenarioId
                ? ScenarioCompletionScenarioId
                : expected.checkpoint;
            if (expected.progress_id != actual.progress_id || expected.user_id != actual.user_id ||
                expectedCheckpoint != actual.checkpoint || expected.score != actual.score ||
                expected.last_played != actual.last_played || expected.progress_percent != actual.progress_percent ||
                expected.play_time != actual.play_time)
            {
                throw new InvalidOperationException("The schema-v5 migration changed progress data beyond the Email checkpoint alias.");
            }
        }
        if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM progress WHERE checkpoint = ?;", SchemaV3ScenarioCompletionScenarioId) != 0)
        {
            throw new InvalidOperationException("An old Email stable checkpoint remained after the schema-v5 migration.");
        }
    }

    private void VerifySchemaV5ScenarioCatalogMigration(List<ScenarioCatalogMigrationRecord> before)
    {
        List<ScenarioCatalogMigrationRecord> after = ReadScenarioCatalogRowsForV5();
        if (before.Count != 3 || after.Count != before.Count)
        {
            throw new InvalidOperationException("The schema-v5 migration changed the fixed scenario catalog row count.");
        }
        for (int index = 0; index < before.Count; index++)
        {
            ScenarioCatalogMigrationRecord expected = before[index];
            ScenarioCatalogMigrationRecord actual = after[index];
            string expectedName = expected.scenario_id == 1 ? "Email Scenario" : expected.scenario_name;
            if (expected.scenario_id != actual.scenario_id || expectedName != actual.scenario_name ||
                expected.scenario_type != actual.scenario_type)
            {
                throw new InvalidOperationException("The schema-v5 migration changed scenario IDs or non-Email catalog rows.");
            }
        }
    }

    private List<ScenarioCatalogMigrationRecord> ReadScenarioCatalogRowsForV5()
    {
        return db.Query<ScenarioCatalogMigrationRecord>(
            "SELECT scenario_id, scenario_name, scenario_type FROM scenarios ORDER BY scenario_id ASC;");
    }

    private List<ScenarioActionPreservationRecord> ReadScenarioActionPreservationRows()
    {
        return db.Query<ScenarioActionPreservationRecord>(@"
            SELECT action_id, user_id, scenario_id, player_action, is_correct, response_time
            FROM scenario_actions ORDER BY action_id ASC;");
    }

    private List<ScenarioCompletionPreservationRecord> ReadScenarioCompletionPreservationRows()
    {
        return db.Query<ScenarioCompletionPreservationRecord>(@"
            SELECT completion_id, user_id, scenario_id, completed_at
            FROM scenario_completions ORDER BY completion_id ASC;");
    }

    private static bool AreScenarioActionRowsEqual(
        List<ScenarioActionPreservationRecord> expected,
        List<ScenarioActionPreservationRecord> actual)
    {
        if (expected.Count != actual.Count) return false;
        for (int index = 0; index < expected.Count; index++)
        {
            ScenarioActionPreservationRecord left = expected[index];
            ScenarioActionPreservationRecord right = actual[index];
            if (left.action_id != right.action_id || left.user_id != right.user_id ||
                left.scenario_id != right.scenario_id || left.player_action != right.player_action ||
                left.is_correct != right.is_correct || left.response_time != right.response_time)
            {
                return false;
            }
        }
        return true;
    }

    private static bool AreScenarioCompletionRowsEqual(
        List<ScenarioCompletionPreservationRecord> expected,
        List<ScenarioCompletionPreservationRecord> actual)
    {
        if (expected.Count != actual.Count) return false;
        for (int index = 0; index < expected.Count; index++)
        {
            ScenarioCompletionPreservationRecord left = expected[index];
            ScenarioCompletionPreservationRecord right = actual[index];
            if (left.completion_id != right.completion_id || left.user_id != right.user_id ||
                left.scenario_id != right.scenario_id || left.completed_at != right.completed_at)
            {
                return false;
            }
        }
        return true;
    }

    private bool TryMigrateCanonicalEmailScenarioPlayerPrefsV5()
    {
        try
        {
            List<ObjectiveNotificationProfileRecord> profiles = db.Query<ObjectiveNotificationProfileRecord>(
                "SELECT user_id FROM users ORDER BY user_id ASC;");
            string[] aliases = { SchemaV3ScenarioCompletionScenarioId, LegacyScenarioCompletionScenarioId, "1" };
            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                if (profile.user_id <= 0) throw new InvalidOperationException("The profile table contains an invalid user ID.");
                string canonicalKey = CreateScenarioEmailReadPreferenceKey(profile.user_id, ScenarioCompletionScenarioId);
                bool hasAnyValue = PlayerPrefs.HasKey(canonicalKey);
                int isRead = PlayerPrefs.GetInt(canonicalKey, 0) == 1 ? 1 : 0;
                foreach (string alias in aliases)
                {
                    string aliasKey = CreateScenarioEmailReadPreferenceKey(profile.user_id, alias);
                    if (PlayerPrefs.HasKey(aliasKey))
                    {
                        hasAnyValue = true;
                        if (PlayerPrefs.GetInt(aliasKey, 0) == 1) isRead = 1;
                    }
                }
                if (hasAnyValue) PlayerPrefs.SetInt(canonicalKey, isRead);
            }
            PlayerPrefs.Save();

            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                string canonicalKey = CreateScenarioEmailReadPreferenceKey(profile.user_id, ScenarioCompletionScenarioId);
                bool hasSource = PlayerPrefs.HasKey(canonicalKey);
                int expectedValue = PlayerPrefs.GetInt(canonicalKey, 0) == 1 ? 1 : 0;
                foreach (string alias in aliases)
                {
                    string aliasKey = CreateScenarioEmailReadPreferenceKey(profile.user_id, alias);
                    if (PlayerPrefs.HasKey(aliasKey))
                    {
                        hasSource = true;
                        if (PlayerPrefs.GetInt(aliasKey, 0) == 1) expectedValue = 1;
                    }
                }
                if (hasSource && PlayerPrefs.GetInt(canonicalKey, -1) != expectedValue)
                {
                    throw new InvalidOperationException("The canonical Email read preference did not verify for profile " + profile.user_id + ".");
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Canonical Email Scenario read preferences were not fully migrated:\n" + ex);
            return false;
        }
    }

    private void CleanupCanonicalEmailScenarioPlayerPrefsV5()
    {
        try
        {
            List<ObjectiveNotificationProfileRecord> profiles = db.Query<ObjectiveNotificationProfileRecord>(
                "SELECT user_id FROM users ORDER BY user_id ASC;");
            string[] aliases = { SchemaV3ScenarioCompletionScenarioId, LegacyScenarioCompletionScenarioId, "1" };
            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                string canonicalKey = CreateScenarioEmailReadPreferenceKey(profile.user_id, ScenarioCompletionScenarioId);
                bool hasAnyValue = PlayerPrefs.HasKey(canonicalKey);
                int expectedValue = PlayerPrefs.GetInt(canonicalKey, 0) == 1 ? 1 : 0;
                foreach (string alias in aliases)
                {
                    string aliasKey = CreateScenarioEmailReadPreferenceKey(profile.user_id, alias);
                    if (!PlayerPrefs.HasKey(aliasKey)) continue;
                    hasAnyValue = true;
                    if (PlayerPrefs.GetInt(aliasKey, 0) == 1) expectedValue = 1;
                }
                if (hasAnyValue && (!PlayerPrefs.HasKey(canonicalKey) || PlayerPrefs.GetInt(canonicalKey, -1) != expectedValue))
                {
                    throw new InvalidOperationException("The canonical Email read preference could not be re-verified before cleanup for profile " + profile.user_id + ".");
                }
            }

            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                foreach (string alias in aliases)
                {
                    PlayerPrefs.DeleteKey(CreateScenarioEmailReadPreferenceKey(profile.user_id, alias));
                }
            }
            PlayerPrefs.Save();
            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                foreach (string alias in aliases)
                {
                    if (PlayerPrefs.HasKey(CreateScenarioEmailReadPreferenceKey(profile.user_id, alias)))
                    {
                        throw new InvalidOperationException("A legacy Email read preference remained after cleanup for profile " + profile.user_id + ".");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("The schema-v5 migration succeeded, but legacy Email read preference cleanup was incomplete:\n" + ex);
        }
    }

    private string GetScenarioResultRowSummary()
    {
        string summary = string.Empty;
        for (int scenarioId = 1; scenarioId <= 3; scenarioId++)
        {
            summary += "c" + scenarioId + ":" + db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenario_completions WHERE scenario_id = ?;", scenarioId) + ";";
            summary += "a" + scenarioId + ":" + db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenario_actions WHERE scenario_id = ?;", scenarioId) + ";";
        }
        return summary;
    }

    private bool TryMigrateEmailRenamePlayerPrefs()
    {
        try
        {
            List<ObjectiveNotificationProfileRecord> profiles = db.Query<ObjectiveNotificationProfileRecord>("SELECT user_id FROM users ORDER BY user_id ASC;");
            string[] oldIds =
            {
                LegacyChecklistTaskObjectiveId, PreviousChecklistTaskObjectiveId,
                LegacyScenarioTaskObjectiveId, PreviousScenarioTaskObjectiveId,
                LegacyScenarioCompletionObjectiveId
            };
            string[] newIds =
            {
                ChecklistTaskObjectiveId, ChecklistTaskObjectiveId,
                ScenarioTaskObjectiveId, ScenarioTaskObjectiveId,
                ScenarioCompletionObjectiveId
            };
            string[] flags = { "seen", "announced", "sound_played" };
            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                if (profile.user_id <= 0) throw new InvalidOperationException("The profile table contains an invalid user ID.");
                HashSet<string> registered = ReadObjectiveNotificationIndex(profile.user_id);
                for (int index = 0; index < oldIds.Length; index++)
                {
                    string oldEncoded = EncodeObjectiveId(oldIds[index]);
                    string newEncoded = EncodeObjectiveId(newIds[index]);
                    bool oldRegistered = registered.Contains(oldEncoded);
                    bool hadValue = false;
                    foreach (string flag in flags)
                    {
                        string oldKey = CreateObjectiveNotificationPreferenceKey(profile.user_id, oldEncoded, flag);
                        string newKey = CreateObjectiveNotificationPreferenceKey(profile.user_id, newEncoded, flag);
                        bool hasOld = PlayerPrefs.HasKey(oldKey);
                        bool hasNew = PlayerPrefs.HasKey(newKey);
                        hadValue |= hasOld || hasNew;
                        if (hasOld || hasNew)
                        {
                            PlayerPrefs.SetInt(newKey, PlayerPrefs.GetInt(oldKey, 0) == 1 || PlayerPrefs.GetInt(newKey, 0) == 1 ? 1 : 0);
                        }
                    }
                    if ((oldRegistered || hadValue) && registered.Add(newEncoded))
                    {
                        List<string> ordered = new List<string>(registered);
                        ordered.Sort(StringComparer.Ordinal);
                        PlayerPrefs.SetString(CreateObjectiveNotificationIndexPreferenceKey(profile.user_id), string.Join(",", ordered.ToArray()));
                    }
                }

                string newEmailKey = CreateScenarioEmailReadPreferenceKey(profile.user_id, SchemaV3ScenarioCompletionScenarioId);
                string[] oldEmailKeys = { CreateScenarioEmailReadPreferenceKey(profile.user_id, LegacyScenarioCompletionScenarioId), CreateScenarioEmailReadPreferenceKey(profile.user_id, "1") };
                bool hasEmail = PlayerPrefs.HasKey(newEmailKey);
                int emailRead = PlayerPrefs.GetInt(newEmailKey, 0) == 1 ? 1 : 0;
                foreach (string oldEmailKey in oldEmailKeys)
                {
                    if (PlayerPrefs.HasKey(oldEmailKey))
                    {
                        hasEmail = true;
                        if (PlayerPrefs.GetInt(oldEmailKey, 0) == 1) emailRead = 1;
                    }
                }
                if (hasEmail) PlayerPrefs.SetInt(newEmailKey, emailRead);
            }
            PlayerPrefs.Save();

            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                HashSet<string> registered = ReadObjectiveNotificationIndex(profile.user_id);
                for (int index = 0; index < oldIds.Length; index++)
                {
                    string oldEncoded = EncodeObjectiveId(oldIds[index]);
                    string newEncoded = EncodeObjectiveId(newIds[index]);
                    bool oldStateExists = false;
                    foreach (string flag in flags)
                    {
                        string oldKey = CreateObjectiveNotificationPreferenceKey(profile.user_id, oldEncoded, flag);
                        string newKey = CreateObjectiveNotificationPreferenceKey(profile.user_id, newEncoded, flag);
                        oldStateExists |= PlayerPrefs.HasKey(oldKey);
                        if (PlayerPrefs.HasKey(oldKey) && PlayerPrefs.GetInt(newKey, -1) !=
                            (PlayerPrefs.GetInt(oldKey, 0) == 1 || PlayerPrefs.GetInt(newKey, 0) == 1 ? 1 : 0))
                        {
                            throw new InvalidOperationException("An objective notification alias value did not verify for profile " + profile.user_id + ".");
                        }
                    }
                    if ((registered.Contains(oldEncoded) || oldStateExists) && !registered.Contains(newEncoded))
                    {
                        throw new InvalidOperationException("An objective notification alias index did not verify for profile " + profile.user_id + ".");
                    }
                }
                string emailKey = CreateScenarioEmailReadPreferenceKey(profile.user_id, SchemaV3ScenarioCompletionScenarioId);
                if (PlayerPrefs.HasKey(emailKey) && PlayerPrefs.GetInt(emailKey, -1) != 1 &&
                    (PlayerPrefs.GetInt(CreateScenarioEmailReadPreferenceKey(profile.user_id, LegacyScenarioCompletionScenarioId), 0) == 1 ||
                     PlayerPrefs.GetInt(CreateScenarioEmailReadPreferenceKey(profile.user_id, "1"), 0) == 1))
                {
                    throw new InvalidOperationException("The Email read preference did not verify for profile " + profile.user_id + ".");
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Email scenario rename preferences were not fully migrated:\n" + ex);
            return false;
        }
    }

    private void CleanupEmailRenamePlayerPrefs()
    {
        try
        {
            List<ObjectiveNotificationProfileRecord> profiles = db.Query<ObjectiveNotificationProfileRecord>("SELECT user_id FROM users ORDER BY user_id ASC;");
            string[] oldIds =
            {
                LegacyChecklistTaskObjectiveId, PreviousChecklistTaskObjectiveId,
                LegacyScenarioTaskObjectiveId, PreviousScenarioTaskObjectiveId,
                LegacyScenarioCompletionObjectiveId
            };
            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                HashSet<string> registered = ReadObjectiveNotificationIndex(profile.user_id);
                foreach (string oldId in oldIds)
                {
                    string encoded = EncodeObjectiveId(oldId);
                    registered.Remove(encoded);
                    PlayerPrefs.DeleteKey(CreateObjectiveNotificationPreferenceKey(profile.user_id, encoded, "seen"));
                    PlayerPrefs.DeleteKey(CreateObjectiveNotificationPreferenceKey(profile.user_id, encoded, "announced"));
                    PlayerPrefs.DeleteKey(CreateObjectiveNotificationPreferenceKey(profile.user_id, encoded, "sound_played"));
                }
                List<string> ordered = new List<string>(registered);
                ordered.Sort(StringComparer.Ordinal);
                PlayerPrefs.SetString(CreateObjectiveNotificationIndexPreferenceKey(profile.user_id), string.Join(",", ordered.ToArray()));
            }
            PlayerPrefs.Save();
        }
        catch (Exception ex)
        {
            Debug.LogError("The schema-v3 migration succeeded, but legacy alias preference cleanup was incomplete:\n" + ex);
        }
    }

    private void ApplyDatabaseSchemaV1Migration()
    {
        List<LegacyScenarioActionMigrationRecord> legacyActions = ReadLegacyScenarioActions();
        List<LegacyScenarioCompletionMigrationRecord> legacyCompletions = ReadLegacyScenarioCompletions();
        ValidateLegacyScenarioRecords(legacyActions, legacyCompletions);

        db.Execute("PRAGMA foreign_keys = OFF;");
        try
        {
            db.RunInTransaction(() =>
            {
                ReconcileIncompleteLegacyDecisionScores();
                SeedAndValidateScenarioCatalog();
                RebuildProgressTableForSchemaV1();
                RebuildScenarioCompletionsForSchemaV1(legacyCompletions);
                RebuildScenarioActionsForSchemaV1(legacyActions);

                if (DoesTableExist(db, "player_decisions"))
                {
                    db.Execute("DROP TABLE player_decisions;");
                }
                if (DoesTableExist(db, "game_sessions"))
                {
                    db.Execute("DROP TABLE game_sessions;");
                }
                if (DoesTableExist(db, "scenario_email_read_state"))
                {
                    db.Execute("DROP TABLE scenario_email_read_state;");
                }

                List<ForeignKeyCheckRecord> violations = db.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
                if (violations.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Schema migration produced " + violations.Count + " foreign-key violation(s); source tables were retained by rollback."
                    );
                }
                ValidateRetainedSchemaV1();
                db.Execute("PRAGMA user_version = " + SchemaV1 + ";");
            });
        }
        finally
        {
            db.Execute("PRAGMA foreign_keys = ON;");
        }
    }

    private bool TestDatabaseSchemaV1MigrationOnDatabaseCopy(string backupPath)
    {
        string testCopyPath = Path.Combine(
            Application.persistentDataPath,
            MigrationTestFilePrefix + Guid.NewGuid().ToString("N") + ".schema_v1.db");
        SQLiteConnection liveConnection = db;
        SQLiteConnection testConnection = null;

        try
        {
            File.Copy(backupPath, testCopyPath, false);
            testConnection = new SQLiteConnection(testCopyPath);
            testConnection.Execute("PRAGMA foreign_keys = ON;");
            db = testConnection;

            int originalUserCount = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users;");
            int originalNotificationCount = GetTableRowCountIfExists("objective_notification_state");
            int originalAssessmentCount = GetTableRowCountIfExists("assessments");
            int originalAssessmentResponseCount = GetTableRowCountIfExists("assessment_responses");
            List<LegacyScenarioActionMigrationRecord> expectedActions = ReadLegacyScenarioActions();
            List<LegacyScenarioCompletionMigrationRecord> expectedCompletions = ReadLegacyScenarioCompletions();
            List<LegacyProgressMigrationRecord> expectedProgress = ReadLegacyProgressMigrationRecords();
            ValidateLegacyScenarioRecords(expectedActions, expectedCompletions);
            ValidateAndMigrateLegacyScenarioEmailPrefs(false);

            ApplyDatabaseSchemaV1Migration();
            ValidateRetainedSchemaV1();
            if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM users;") != originalUserCount ||
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM progress;") != originalUserCount ||
                GetTableRowCountIfExists("objective_notification_state") != originalNotificationCount ||
                GetTableRowCountIfExists("assessments") != originalAssessmentCount ||
                GetTableRowCountIfExists("assessment_responses") != originalAssessmentResponseCount ||
                !VerifyMigratedScenarioRecords(expectedActions, expectedCompletions) ||
                !VerifyMigratedProgressRecords(expectedProgress))
            {
                Debug.LogError("The disposable schema migration copy failed its retained-data verification.");
                return false;
            }

            List<ForeignKeyCheckRecord> foreignKeyIssues = db.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
            if (foreignKeyIssues.Count > 0)
            {
                Debug.LogError("The disposable schema migration copy has " + foreignKeyIssues.Count + " foreign-key violation(s).");
                return false;
            }

            Debug.Log("Disposable schema-v1 migration preflight passed; retained progress, scenario results, assessments, and objective state were verified.");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Disposable schema-v1 migration preflight failed:\n" + ex);
            return false;
        }
        finally
        {
            if (testConnection != null)
            {
                testConnection.Close();
            }
            db = liveConnection;
            DeleteDatabaseFileAndSidecars(testCopyPath);
        }
    }

    private int GetTableRowCountIfExists(string tableName)
    {
        return DoesTableExist(db, tableName)
            ? db.ExecuteScalar<int>("SELECT COUNT(*) FROM \"" + tableName + "\";")
            : 0;
    }

    private bool VerifyMigratedScenarioRecords(
        List<LegacyScenarioActionMigrationRecord> expectedActions,
        List<LegacyScenarioCompletionMigrationRecord> expectedCompletions)
    {
        if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenario_actions;") != expectedActions.Count ||
            db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenario_completions;") != expectedCompletions.Count)
        {
            return false;
        }

        foreach (LegacyScenarioCompletionMigrationRecord completion in expectedCompletions)
        {
            int scenarioId;
            if (!TryMapScenarioId(completion.scenario_id, out scenarioId) ||
                db.ExecuteScalar<int>(@"
                    SELECT COUNT(*) FROM scenario_completions
                    WHERE user_id = ? AND scenario_id = ? AND completed_at = ?;
                ", completion.user_id, scenarioId, completion.completed_at) != 1)
            {
                return false;
            }
        }

        foreach (LegacyScenarioActionMigrationRecord action in expectedActions)
        {
            int scenarioId;
            if (!TryMapScenarioId(action.scenario_id, out scenarioId))
            {
                return false;
            }
            string playerAction = action.action_name;
            int isCorrect = action.is_current_shape
                ? action.outcome_value
                : (string.Equals(action.outcome_name, "reported-email", StringComparison.Ordinal) ? 1 : 0);
            double responseTime = action.is_current_shape ? action.response_seconds : action.response_time_ms / 1000d;
            if (db.ExecuteScalar<int>(@"
                    SELECT COUNT(*) FROM scenario_actions
                    WHERE user_id = ? AND scenario_id = ? AND player_action = ?
                        AND is_correct = ? AND response_time = ?;
                ", action.user_id, scenarioId, playerAction, isCorrect, responseTime) != 1)
            {
                return false;
            }
        }

        return true;
    }

    private bool VerifyMigratedProgressRecords(List<LegacyProgressMigrationRecord> expectedProgress)
    {
        foreach (LegacyProgressMigrationRecord expected in expectedProgress)
        {
            List<LegacyProgressMigrationRecord> actualRows = db.Query<LegacyProgressMigrationRecord>(@"
                SELECT progress_id, user_id, checkpoint, score, last_played, progress_percent, play_time
                FROM progress WHERE user_id = ?;
            ", expected.user_id);
            if (actualRows.Count != 1)
            {
                return false;
            }

            LegacyProgressMigrationRecord actual = actualRows[0];
            if (expected.progress_id > 0 && expected.progress_id != actual.progress_id ||
                expected.checkpoint != actual.checkpoint || expected.last_played != actual.last_played ||
                expected.progress_percent != actual.progress_percent || expected.play_time != actual.play_time)
            {
                return false;
            }
        }

        return true;
    }

    private void ValidateRetainedSchemaV1()
    {
        string[] expectedProgressColumns = { "progress_id", "user_id", "checkpoint", "score", "last_played", "progress_percent", "play_time" };
        List<TableColumn> actualProgressColumns = db.Query<TableColumn>("PRAGMA table_info(progress);");
        if (actualProgressColumns.Count != expectedProgressColumns.Length)
        {
            throw new InvalidOperationException("The progress table does not match schema version 1.");
        }
        for (int index = 0; index < expectedProgressColumns.Length; index++)
        {
            if (actualProgressColumns[index].name != expectedProgressColumns[index])
            {
                throw new InvalidOperationException("The progress table does not match schema version 1 at column " + index + ".");
            }
        }
        if (!DoesTableExist(db, "scenarios") || !DoesTableExist(db, "scenario_completions") ||
            !DoesTableExist(db, "scenario_actions") || DoesTableExist(db, "game_sessions") ||
            DoesTableExist(db, "player_decisions") || DoesTableExist(db, "scenario_email_read_state"))
        {
            throw new InvalidOperationException("The retained schema is incomplete or still contains legacy session tables.");
        }
        int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
        string expectedEmailScenarioName = GetEmailScenarioCatalogNameForSchema(schemaVersion);
        if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios;") != 3 ||
            db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios WHERE scenario_id = 1 AND scenario_name = ? AND scenario_type = 'Email';", expectedEmailScenarioName) != 1 ||
            db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios WHERE scenario_id = 2 AND scenario_name = 'Message Scenario' AND scenario_type = 'Message';") != 1 ||
            db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios WHERE scenario_id = 3 AND scenario_name = 'Phone Call Scenario' AND scenario_type = 'Phone Call';") != 1)
        {
            throw new InvalidOperationException("The fixed scenario catalog does not match the approved 1/2/3 mapping.");
        }

        string[] expectedCompletionColumns = { "completion_id", "user_id", "scenario_id", "completed_at" };
        string[] expectedActionColumns = { "action_id", "user_id", "scenario_id", "player_action", "is_correct", "response_time" };
        List<TableColumn> scenarioColumns = db.Query<TableColumn>("PRAGMA table_info(scenarios);");
        List<TableColumn> actualCompletionColumns = db.Query<TableColumn>("PRAGMA table_info(scenario_completions);");
        List<TableColumn> actualActionColumns = db.Query<TableColumn>("PRAGMA table_info(scenario_actions);");
        if (!HasExactColumnList(scenarioColumns, new[] { "scenario_id", "scenario_name", "scenario_type" }) ||
            !HasColumnType(scenarioColumns, "scenario_id", "INTEGER") || scenarioColumns[0].pk != 1 ||
            !HasExactColumnList(actualCompletionColumns, expectedCompletionColumns) ||
            !HasColumnType(actualCompletionColumns, "scenario_id", "INTEGER") ||
            !HasExactColumnList(actualActionColumns, expectedActionColumns) ||
            !HasColumnType(actualActionColumns, "scenario_id", "INTEGER") ||
            !HasForeignKey("progress", "user_id", "users", "user_id") ||
            !HasForeignKey("scenario_completions", "user_id", "users", "user_id") ||
            !HasForeignKey("scenario_completions", "scenario_id", "scenarios", "scenario_id") ||
            !HasForeignKey("scenario_actions", "user_id", "users", "user_id") ||
            !HasForeignKey("scenario_actions", "scenario_id", "scenarios", "scenario_id") ||
            !HasExpectedUniqueConstraint("progress", "USER_IDINTEGERNOTNULLUNIQUE") ||
            !HasExpectedUniqueConstraint("scenario_completions", "UNIQUE(USER_ID,SCENARIO_ID)") ||
            !HasExpectedUniqueConstraint("scenario_actions", "UNIQUE(USER_ID,SCENARIO_ID)"))
        {
            throw new InvalidOperationException("Scenario result tables or profile progress constraints do not match schema version 1.");
        }
    }

    private static bool HasExactColumnList(List<TableColumn> columns, string[] expectedNames)
    {
        if (columns == null || columns.Count != expectedNames.Length)
        {
            return false;
        }
        for (int index = 0; index < expectedNames.Length; index++)
        {
            if (columns[index].name != expectedNames[index])
            {
                return false;
            }
        }
        return true;
    }

    private static bool HasColumnType(List<TableColumn> columns, string columnName, string expectedType)
    {
        if (columns == null)
        {
            return false;
        }
        foreach (TableColumn column in columns)
        {
            if (column.name == columnName)
            {
                return string.Equals(column.type, expectedType, StringComparison.OrdinalIgnoreCase);
            }
        }
        return false;
    }

    private bool HasForeignKey(string tableName, string columnName, string referencedTable, string referencedColumn)
    {
        List<ForeignKeyDefinition> foreignKeys = db.Query<ForeignKeyDefinition>(
            "PRAGMA foreign_key_list(\"" + tableName + "\");");
        foreach (ForeignKeyDefinition foreignKey in foreignKeys)
        {
            if (foreignKey.from == columnName && foreignKey.table == referencedTable && foreignKey.to == referencedColumn)
            {
                return true;
            }
        }
        return false;
    }

    private bool HasExpectedUniqueConstraint(string tableName, string expectedConstraint)
    {
        string createSql = db.ExecuteScalar<string>(
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = ? LIMIT 1;", tableName);
        if (string.IsNullOrEmpty(createSql))
        {
            return false;
        }
        string compactSql = string.Empty;
        foreach (char character in createSql)
        {
            if (!char.IsWhiteSpace(character))
            {
                compactSql += char.ToUpperInvariant(character);
            }
        }
        return compactSql.Contains(expectedConstraint);
    }

    private void SeedAndValidateScenarioCatalog()
    {
        int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
        bool tableExists = DoesTableExist(db, "scenarios");
        List<ScenarioCatalogSourceMigrationRecord> existingRows = new List<ScenarioCatalogSourceMigrationRecord>();
        bool schemaIsCurrent = false;
        if (tableExists)
        {
            List<TableColumn> columns = db.Query<TableColumn>("PRAGMA table_info(scenarios);");
            schemaIsCurrent = columns.Count == 3 && columns[0].name == "scenario_id" &&
                              columns[1].name == "scenario_name" && columns[2].name == "scenario_type";
            if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios;") > 0)
            {
                if (!HasColumn(columns, "scenario_id") || !HasColumn(columns, "scenario_name") || !HasColumn(columns, "scenario_type"))
                {
                    throw new InvalidOperationException("The legacy scenario catalog has an unsupported non-empty schema; migration stopped.");
                }
                existingRows = db.Query<ScenarioCatalogSourceMigrationRecord>(@"
                    SELECT CAST(scenario_id AS TEXT) AS scenario_id, scenario_name, scenario_type FROM scenarios;
                ");
            }
        }

        HashSet<int> mappedScenarioIds = new HashSet<int>();
        foreach (ScenarioCatalogSourceMigrationRecord existing in existingRows)
        {
            int mappedScenarioId;
            if (!TryMapScenarioId(existing.scenario_id, out mappedScenarioId) || !mappedScenarioIds.Add(mappedScenarioId))
            {
                throw new InvalidOperationException(
                    "The legacy scenario catalog contains an unknown or duplicate scenario mapping; migration stopped without deleting it."
                );
            }

            string expectedName = mappedScenarioId == 1
                ? GetEmailScenarioCatalogNameForSchema(schemaVersion)
                : GetScenarioName(mappedScenarioId);
            string legacyName = GetScenarioType(mappedScenarioId);
            bool isEmailScenarioAlias = mappedScenarioId == 1 &&
                (string.Equals(existing.scenario_id, ScenarioCompletionScenarioId, StringComparison.Ordinal) ||
                 string.Equals(existing.scenario_id, SchemaV3ScenarioCompletionScenarioId, StringComparison.Ordinal) ||
                 string.Equals(existing.scenario_id, LegacyScenarioCompletionScenarioId, StringComparison.Ordinal));
            if (existing.scenario_name != expectedName && existing.scenario_name != legacyName && !isEmailScenarioAlias)
            {
                throw new InvalidOperationException(
                    "Scenario catalog ID '" + existing.scenario_id + "' has an ambiguous name; migration stopped."
                );
            }
            if (existing.scenario_type != GetScenarioType(mappedScenarioId) && !isEmailScenarioAlias)
            {
                throw new InvalidOperationException(
                    "Scenario catalog ID '" + existing.scenario_id + "' has an ambiguous type; migration stopped."
                );
            }
        }

        if (tableExists && (!schemaIsCurrent || existingRows.Count != 3 ||
            existingRows.Exists(row => !IsCanonicalScenarioCatalogRow(row, schemaVersion))))
        {
            EnsureNoUnexpectedScenarioDependents();
            db.Execute("DROP TABLE scenarios;");
            tableExists = false;
        }

        if (!tableExists)
        {
            db.Execute(@"
                CREATE TABLE scenarios
                (
                    scenario_id INTEGER PRIMARY KEY,
                    scenario_name TEXT NOT NULL,
                    scenario_type TEXT NOT NULL
                );
            ");
        }
        ValidateScenarioCatalogRow(1, GetEmailScenarioCatalogNameForSchema(schemaVersion), "Email");
        ValidateScenarioCatalogRow(2, "Message Scenario", "Message");
        ValidateScenarioCatalogRow(3, "Phone Call Scenario", "Phone Call");
    }

    private static string GetScenarioName(int scenarioId)
    {
        if (scenarioId == 1) return "Email Scenario";
        if (scenarioId == 2) return "Message Scenario";
        if (scenarioId == 3) return "Phone Call Scenario";
        throw new ArgumentOutOfRangeException("scenarioId");
    }

    private static string GetEmailScenarioCatalogNameForSchema(int schemaVersion)
    {
        return schemaVersion >= SchemaV3 && schemaVersion < CurrentSchemaVersion
            ? "Email Security Scenario"
            : GetScenarioName(1);
    }

    private static string GetScenarioType(int scenarioId)
    {
        if (scenarioId == 1) return "Email";
        if (scenarioId == 2) return "Message";
        if (scenarioId == 3) return "Phone Call";
        throw new ArgumentOutOfRangeException("scenarioId");
    }

    private static bool IsCanonicalScenarioCatalogRow(ScenarioCatalogSourceMigrationRecord row, int schemaVersion)
    {
        int scenarioId;
        string expectedName;
        if (!TryMapScenarioId(row.scenario_id, out scenarioId))
        {
            return false;
        }
        expectedName = scenarioId == 1
            ? GetEmailScenarioCatalogNameForSchema(schemaVersion)
            : GetScenarioName(scenarioId);
        return row.scenario_id == scenarioId.ToString() &&
               row.scenario_name == expectedName &&
               row.scenario_type == GetScenarioType(scenarioId);
    }

    private void EnsureNoUnexpectedScenarioDependents()
    {
        List<SqliteTableName> tables = db.Query<SqliteTableName>(@"
            SELECT name FROM sqlite_master
            WHERE type = 'table' AND name NOT LIKE 'sqlite_%';
        ");
        foreach (SqliteTableName table in tables)
        {
            if (table.name == "scenarios")
            {
                continue;
            }
            List<ForeignKeyDefinition> foreignKeys = db.Query<ForeignKeyDefinition>(
                "PRAGMA foreign_key_list(\"" + table.name.Replace("\"", "\"\"") + "\");");
            foreach (ForeignKeyDefinition foreignKey in foreignKeys)
            {
                if (foreignKey.table == "scenarios" && table.name != "scenario_actions" && table.name != "scenario_completions")
                {
                    throw new InvalidOperationException(
                        "Scenario catalog migration stopped because unsupported table '" + table.name + "' references scenarios."
                    );
                }
            }
        }
    }

    private void ValidateScenarioCatalogRow(int scenarioId, string scenarioName, string scenarioType)
    {
        int existingRows = db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenarios WHERE scenario_id = ?;", scenarioId);
        if (existingRows > 0)
        {
            ScenarioCatalogMigrationRecord existing = db.Query<ScenarioCatalogMigrationRecord>(
                "SELECT scenario_id, scenario_name, scenario_type FROM scenarios WHERE scenario_id = ?;", scenarioId)[0];
            if (existing.scenario_name != scenarioName || existing.scenario_type != scenarioType)
            {
                throw new InvalidOperationException(
                    "Scenario catalog ID " + scenarioId + " conflicts with the approved fixed mapping; migration stopped."
                );
            }
            return;
        }
        db.Execute("INSERT INTO scenarios (scenario_id, scenario_name, scenario_type) VALUES (?, ?, ?);",
            scenarioId, scenarioName, scenarioType);
    }

    private static bool TryMapScenarioId(string stableScenarioId, out int scenarioId)
    {
        scenarioId = 0;
        if (string.IsNullOrWhiteSpace(stableScenarioId))
        {
            return false;
        }

        string normalizedScenarioId = stableScenarioId.Trim();
        if (string.Equals(normalizedScenarioId, ScenarioCompletionScenarioId, StringComparison.Ordinal) ||
            string.Equals(normalizedScenarioId, SchemaV3ScenarioCompletionScenarioId, StringComparison.Ordinal) ||
            string.Equals(normalizedScenarioId, LegacyScenarioCompletionScenarioId, StringComparison.Ordinal))
        {
            scenarioId = 1;
            return true;
        }
        if (int.TryParse(normalizedScenarioId, out scenarioId) && scenarioId >= 1 && scenarioId <= 3)
        {
            return true;
        }

        scenarioId = 0;
        return false;
    }

    private List<LegacyScenarioCompletionMigrationRecord> ReadLegacyScenarioCompletions()
    {
        if (!DoesTableExist(db, "scenario_completions"))
        {
            return new List<LegacyScenarioCompletionMigrationRecord>();
        }
        List<TableColumn> columns = db.Query<TableColumn>("PRAGMA table_info(scenario_completions);");
        if (!HasColumn(columns, "user_id") || !HasColumn(columns, "scenario_id") || !HasColumn(columns, "completed_at"))
        {
            throw new InvalidOperationException("Legacy scenario_completions has an unsupported schema; no source rows were removed.");
        }
        string idExpression = HasColumn(columns, "completion_id") ? "completion_id" : "0 AS completion_id";
        return db.Query<LegacyScenarioCompletionMigrationRecord>(
            "SELECT " + idExpression + ", user_id, scenario_id, completed_at FROM scenario_completions ORDER BY user_id, scenario_id;");
    }

    private List<LegacyScenarioActionMigrationRecord> ReadLegacyScenarioActions()
    {
        List<LegacyScenarioActionMigrationRecord> records = new List<LegacyScenarioActionMigrationRecord>();
        if (!DoesTableExist(db, "scenario_actions"))
        {
            return records;
        }
        List<TableColumn> columns = db.Query<TableColumn>("PRAGMA table_info(scenario_actions);");
        if (HasColumn(columns, "player_action") && HasColumn(columns, "is_correct") && HasColumn(columns, "response_time") && HasColumn(columns, "user_id"))
        {
            List<LegacyScenarioActionMigrationRecord> currentRows = db.Query<LegacyScenarioActionMigrationRecord>(
                "SELECT action_id, user_id, CAST(scenario_id AS TEXT) AS scenario_id, player_action AS action_name, " +
                "is_correct AS outcome_value, response_time AS response_seconds, '' AS outcome_name, '' AS action_at, " +
                "0 AS session_id, 0 AS sequence_number FROM scenario_actions;");
            foreach (LegacyScenarioActionMigrationRecord row in currentRows)
            {
                row.is_current_shape = true;
                records.Add(row);
            }
            return SelectLatestLegacyScenarioActions(records);
        }
        if (!DoesTableExist(db, "game_sessions") || !HasColumn(columns, "session_id") ||
            !HasColumn(columns, "scenario_id") || !HasColumn(columns, "action_id") ||
            !HasColumn(columns, "outcome_category") || !HasColumn(columns, "response_time_ms"))
        {
            if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenario_actions;") > 0)
            {
                throw new InvalidOperationException("Legacy scenario_actions has unsupported columns; no action rows were removed.");
            }
            return records;
        }

        string actionPrimaryKey = HasColumn(columns, "scenario_action_id") ? "sa.scenario_action_id" : "0";
        string timeSelection = HasColumn(columns, "action_at") ? "sa.action_at" : "''";
        string sequenceSelection = HasColumn(columns, "sequence_number") ? "sa.sequence_number" : "0";
        records = db.Query<LegacyScenarioActionMigrationRecord>(@"
            SELECT " + actionPrimaryKey + @" AS action_id,
                gs.user_id AS user_id,
                sa.scenario_id AS scenario_id,
                sa.action_id AS action_name,
                sa.outcome_category AS outcome_name,
                sa.response_time_ms AS response_time_ms,
                " + timeSelection + @" AS action_at,
                sa.session_id AS session_id,
                " + sequenceSelection + @" AS sequence_number
            FROM scenario_actions sa
            INNER JOIN game_sessions gs ON gs.session_id = sa.session_id;
        ");
        int sourceRowCount = db.ExecuteScalar<int>("SELECT COUNT(*) FROM scenario_actions;");
        if (records.Count != sourceRowCount)
        {
            throw new InvalidOperationException(
                "Some legacy scenario actions have no matching session owner; migration stopped without dropping them."
            );
        }
        return SelectLatestLegacyScenarioActions(records);
    }

    private List<LegacyScenarioActionMigrationRecord> SelectLatestLegacyScenarioActions(
        List<LegacyScenarioActionMigrationRecord> actions)
    {
        Dictionary<string, LegacyScenarioActionMigrationRecord> latestByProfileAndScenario =
            new Dictionary<string, LegacyScenarioActionMigrationRecord>(StringComparer.Ordinal);
        foreach (LegacyScenarioActionMigrationRecord action in actions)
        {
            int mappedScenarioId;
            if (action == null || action.user_id <= 0 || !TryMapScenarioId(action.scenario_id, out mappedScenarioId))
            {
                throw new InvalidOperationException("A legacy scenario action has an unmapped profile/scenario; source data was retained.");
            }

            if (action.is_current_shape)
            {
                if (string.IsNullOrWhiteSpace(action.action_name) ||
                    (action.outcome_value != 0 && action.outcome_value != 1) ||
                    double.IsNaN(action.response_seconds) || double.IsInfinity(action.response_seconds) ||
                    action.response_seconds < 0d)
                {
                    throw new InvalidOperationException("A current-shaped scenario action contains invalid values; source data was retained.");
                }
            }
            else
            {
                bool isReport = string.Equals(action.action_name, "report", StringComparison.Ordinal);
                bool isVerify = string.Equals(action.action_name, "verify", StringComparison.Ordinal);
                bool reportedEmail = string.Equals(action.outcome_name, "reported-email", StringComparison.Ordinal);
                bool unsafeEntry = string.Equals(action.outcome_name, "unsafe-credential-entry", StringComparison.Ordinal);
                if ((!isReport && !isVerify) || (!reportedEmail && !unsafeEntry) ||
                    (isReport != reportedEmail) || action.response_time_ms < 0)
                {
                    throw new InvalidOperationException(
                        "Unsupported legacy scenario action/outcome ('" + action.action_name + "', '" + action.outcome_name + "'); source data was retained."
                    );
                }
            }

            string key = action.user_id + ":" + mappedScenarioId;
            LegacyScenarioActionMigrationRecord previous;
            if (!latestByProfileAndScenario.TryGetValue(key, out previous) ||
                IsLaterLegacyScenarioAction(action, previous))
            {
                latestByProfileAndScenario[key] = action;
            }
        }

        List<LegacyScenarioActionMigrationRecord> selected =
            new List<LegacyScenarioActionMigrationRecord>(latestByProfileAndScenario.Values);
        selected.Sort((left, right) =>
        {
            int userComparison = left.user_id.CompareTo(right.user_id);
            if (userComparison != 0)
            {
                return userComparison;
            }
            int leftScenarioId;
            int rightScenarioId;
            TryMapScenarioId(left.scenario_id, out leftScenarioId);
            TryMapScenarioId(right.scenario_id, out rightScenarioId);
            return leftScenarioId.CompareTo(rightScenarioId);
        });
        return selected;
    }

    private static bool IsLaterLegacyScenarioAction(
        LegacyScenarioActionMigrationRecord candidate,
        LegacyScenarioActionMigrationRecord previous)
    {
        int timestampComparison = string.CompareOrdinal(candidate.action_at ?? string.Empty, previous.action_at ?? string.Empty);
        if (timestampComparison != 0)
        {
            return timestampComparison > 0;
        }
        int sessionComparison = candidate.session_id.CompareTo(previous.session_id);
        if (sessionComparison != 0)
        {
            return sessionComparison > 0;
        }
        int sequenceComparison = candidate.sequence_number.CompareTo(previous.sequence_number);
        if (sequenceComparison != 0)
        {
            return sequenceComparison > 0;
        }
        return candidate.action_id > previous.action_id;
    }

    private void ValidateLegacyScenarioRecords(
        List<LegacyScenarioActionMigrationRecord> actions,
        List<LegacyScenarioCompletionMigrationRecord> completions)
    {
        HashSet<string> completionKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (LegacyScenarioCompletionMigrationRecord completion in completions)
        {
            int mappedScenarioId;
            if (completion.user_id <= 0 || string.IsNullOrEmpty(completion.completed_at) ||
                !TryMapScenarioId(completion.scenario_id, out mappedScenarioId))
            {
                throw new InvalidOperationException("Unsupported legacy scenario completion for ID '" + completion.scenario_id + "'; source data was retained.");
            }
            if (!completionKeys.Add(completion.user_id + ":" + mappedScenarioId))
            {
                throw new InvalidOperationException(
                    "Multiple legacy completions map to the same profile/scenario; migration stopped instead of discarding ambiguous rows."
                );
            }
        }

        HashSet<string> actionKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (LegacyScenarioActionMigrationRecord action in actions)
        {
            int mappedScenarioId;
            if (action.user_id <= 0 || !TryMapScenarioId(action.scenario_id, out mappedScenarioId))
            {
                throw new InvalidOperationException("Unsupported legacy scenario action scenario ID '" + action.scenario_id + "'; source data was retained.");
            }
            if (!actionKeys.Add(action.user_id + ":" + mappedScenarioId))
            {
                throw new InvalidOperationException(
                    "Multiple legacy actions map to the unique profile/scenario result row; migration stopped instead of selecting or deleting one."
                );
            }
            if (action.is_current_shape)
            {
                if (string.IsNullOrWhiteSpace(action.action_name) || (action.outcome_value != 0 && action.outcome_value != 1) ||
                    action.response_seconds < 0d || double.IsNaN(action.response_seconds) || double.IsInfinity(action.response_seconds))
                {
                    throw new InvalidOperationException("A current-shaped scenario action row contains invalid values; migration stopped.");
                }
            }
            else
            {
                bool isReport = string.Equals(action.action_name, "report", StringComparison.Ordinal);
                bool isVerify = string.Equals(action.action_name, "verify", StringComparison.Ordinal);
                bool reportedEmail = string.Equals(action.outcome_name, "reported-email", StringComparison.Ordinal);
                bool unsafeEntry = string.Equals(action.outcome_name, "unsafe-credential-entry", StringComparison.Ordinal);
                if ((!isReport && !isVerify) || (!reportedEmail && !unsafeEntry) ||
                    (isReport != reportedEmail) || action.response_time_ms < 0)
                {
                    throw new InvalidOperationException(
                        "Unsupported legacy scenario action/outcome ('" + action.action_name + "', '" + action.outcome_name + "'); source data was retained."
                    );
                }
            }
        }
    }

    private bool ValidateAndMigrateLegacyScenarioEmailPrefs(bool persistPreferences)
    {
        if (!DoesTableExist(db, "scenario_email_read_state"))
        {
            return true;
        }
        List<LegacyScenarioEmailReadMigrationRecord> records = db.Query<LegacyScenarioEmailReadMigrationRecord>(
            "SELECT user_id, scenario_id, is_read FROM scenario_email_read_state;");
        HashSet<string> migratedPreferenceKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (LegacyScenarioEmailReadMigrationRecord record in records)
        {
            int scenarioId;
            if (record.user_id <= 0 || db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ?;", record.user_id) != 1 ||
                (record.is_read != 0 && record.is_read != 1) || !TryMapScenarioId(record.scenario_id, out scenarioId))
            {
                throw new InvalidOperationException("Unsupported legacy scenario email read row; source table was retained.");
            }

            string preferenceKey = CreateScenarioEmailReadPreferenceKey(record.user_id, record.scenario_id);
            if (!migratedPreferenceKeys.Add(record.user_id + ":" + scenarioId))
            {
                throw new InvalidOperationException(
                    "Multiple legacy email-read rows map to the same profile/scenario; source data was retained."
                );
            }
            if (record.is_read == 1 && PlayerPrefs.HasKey(preferenceKey) && PlayerPrefs.GetInt(preferenceKey) != 1)
            {
                throw new InvalidOperationException(
                    "Legacy email-read state conflicts with PlayerPrefs for profile " + record.user_id +
                    "; the source table was retained until the conflict is resolved."
                );
            }
            if (persistPreferences && record.is_read == 1)
            {
                PlayerPrefs.SetInt(preferenceKey, 1);
            }
        }
        if (persistPreferences)
        {
            PlayerPrefs.Save();
        }
        return true;
    }

    private void MigrateLegacyHintStateBeforeRemovingSessionIds()
    {
        if (!DoesTableExist(db, "progress"))
        {
            return;
        }
        List<TableColumn> columns = db.Query<TableColumn>("PRAGMA table_info(progress);");
        if (!HasColumn(columns, "current_session_id"))
        {
            return;
        }
        List<LegacyProgressSessionMigrationRecord> records = db.Query<LegacyProgressSessionMigrationRecord>(
            "SELECT user_id, COALESCE(current_session_id, 0) AS current_session_id FROM progress;");
        foreach (LegacyProgressSessionMigrationRecord record in records)
        {
            if (record.user_id <= 0 || record.current_session_id <= 0)
            {
                continue;
            }

            string profileHintKey = ScenarioHintPreferencePrefix + record.user_id;
            string legacySessionHintKey = ScenarioHintPreferencePrefix + record.user_id + "." + record.current_session_id;
            bool hasProfileHint = PlayerPrefs.HasKey(profileHintKey);
            bool hasLegacySessionHint = PlayerPrefs.HasKey(legacySessionHintKey);
            ScenarioHintController.MigrateRemainingHintCountToProfile(record.user_id, record.current_session_id);
            if (hasLegacySessionHint && !hasProfileHint && !PlayerPrefs.HasKey(profileHintKey))
            {
                throw new InvalidOperationException(
                    "A session-scoped hint count could not be copied to profile storage; session tables were retained."
                );
            }
        }
    }

    private void ReconcileIncompleteLegacyDecisionScores()
    {
        if (!DoesTableExist(db, "player_decisions") || !DoesTableExist(db, "game_sessions") ||
            !DoesTableExist(db, "scenario_completions"))
        {
            return;
        }
        int incompleteCount = db.ExecuteScalar<int>(@"
            SELECT COUNT(*)
            FROM player_decisions pd
            INNER JOIN game_sessions gs ON gs.session_id = pd.session_id
            WHERE pd.scenario_id = ?
                AND NOT EXISTS (
                    SELECT 1 FROM scenario_completions sc
                    WHERE sc.user_id = gs.user_id AND sc.scenario_id = pd.scenario_id
                );
        ", LegacyScenarioCompletionScenarioId);
        if (incompleteCount == 0)
        {
            return;
        }
        List<TableColumn> progressColumns = db.Query<TableColumn>("PRAGMA table_info(progress);");
        if (!HasColumn(progressColumns, "score"))
        {
            throw new InvalidOperationException("Cannot reconcile legacy decision scores because progress.score is missing.");
        }
        db.Execute(@"
            UPDATE progress
            SET score = score - COALESCE((
                SELECT SUM(pd.score_delta)
                FROM player_decisions pd
                INNER JOIN game_sessions gs ON gs.session_id = pd.session_id
                WHERE gs.user_id = progress.user_id
                    AND pd.scenario_id = ?
                    AND NOT EXISTS (
                        SELECT 1 FROM scenario_completions sc
                        WHERE sc.user_id = gs.user_id AND sc.scenario_id = pd.scenario_id
                    )
            ), 0)
            WHERE user_id IN (
                SELECT DISTINCT gs.user_id
                FROM player_decisions pd
                INNER JOIN game_sessions gs ON gs.session_id = pd.session_id
                WHERE pd.scenario_id = ?
                    AND NOT EXISTS (
                        SELECT 1 FROM scenario_completions sc
                        WHERE sc.user_id = gs.user_id AND sc.scenario_id = pd.scenario_id
                    )
            );
        ", LegacyScenarioCompletionScenarioId, LegacyScenarioCompletionScenarioId);
    }

    private List<LegacyProgressMigrationRecord> ReadLegacyProgressMigrationRecords()
    {
        if (!DoesTableExist(db, "progress"))
        {
            return new List<LegacyProgressMigrationRecord>();
        }

        List<TableColumn> columns = db.Query<TableColumn>("PRAGMA table_info(progress);");
        if (!HasColumn(columns, "user_id"))
        {
            throw new InvalidOperationException("Legacy progress has no user_id column; migration stopped without dropping it.");
        }
        string progressId = HasColumn(columns, "progress_id") ? "progress_id" : "rowid AS progress_id";
        string checkpoint = HasColumn(columns, "checkpoint") ? "checkpoint" :
            (HasColumn(columns, "current_checkpoint") ? "current_checkpoint" : "NULL AS checkpoint");
        string score = HasColumn(columns, "score") ? "score" : "0 AS score";
        string lastPlayed = HasColumn(columns, "last_played") ? "last_played" : "NULL AS last_played";
        string percent = HasColumn(columns, "progress_percent") ? "progress_percent" : "0 AS progress_percent";
        string playTime = HasColumn(columns, "play_time") ? "play_time" :
            (HasColumn(columns, "total_play_time_seconds") ? "total_play_time_seconds" : "0 AS play_time");
        List<LegacyProgressMigrationRecord> rows = db.Query<LegacyProgressMigrationRecord>(
            "SELECT " + progressId + ", user_id, " + checkpoint + ", " + score + ", " + lastPlayed + ", " + percent + ", " + playTime + " FROM progress ORDER BY user_id;");
        foreach (LegacyProgressMigrationRecord row in rows)
        {
            if (double.IsNaN(row.play_time) || double.IsInfinity(row.play_time) || row.play_time < 0d ||
                double.IsNaN(row.progress_percent) || double.IsInfinity(row.progress_percent) ||
                row.progress_percent < 0d || row.progress_percent > 100d)
            {
                throw new InvalidOperationException(
                    "Legacy progress contains invalid play-time or percent data; migration stopped rather than normalizing away the source value."
                );
            }
        }
        return rows;
    }

    private void RebuildProgressTableForSchemaV1()
    {
        if (!DoesTableExist(db, "progress"))
        {
            db.Execute(@"
                CREATE TABLE progress_migration_new_bezi
                (
                    progress_id INTEGER PRIMARY KEY AUTOINCREMENT,
                    user_id INTEGER NOT NULL UNIQUE,
                    checkpoint TEXT NULL,
                    score INTEGER NOT NULL DEFAULT 0,
                    last_played TEXT NULL,
                    progress_percent REAL NOT NULL DEFAULT 0,
                    play_time REAL NOT NULL DEFAULT 0,
                    FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE
                );
            ");
            db.Execute(@"INSERT INTO progress_migration_new_bezi (user_id, checkpoint, score, last_played, progress_percent, play_time)
                SELECT user_id, '" + InitialProfileCheckpointId + "', 0, NULL, 0, 0 FROM users;");
            db.Execute("ALTER TABLE progress_migration_new_bezi RENAME TO progress;");
            return;
        }

        List<LegacyProgressMigrationRecord> rows = ReadLegacyProgressMigrationRecords();
        HashSet<int> existingUserIds = new HashSet<int>();
        db.Execute("DROP TABLE IF EXISTS progress_migration_new_bezi;");
        db.Execute(@"
            CREATE TABLE progress_migration_new_bezi
            (
                progress_id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL UNIQUE,
                checkpoint TEXT NULL,
                score INTEGER NOT NULL DEFAULT 0,
                last_played TEXT NULL,
                progress_percent REAL NOT NULL DEFAULT 0,
                play_time REAL NOT NULL DEFAULT 0,
                FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE
            );
        ");
        foreach (LegacyProgressMigrationRecord row in rows)
        {
            if (row.user_id <= 0 || !existingUserIds.Add(row.user_id) ||
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ?;", row.user_id) != 1)
            {
                throw new InvalidOperationException("Legacy progress contains a duplicate or orphan user row; migration stopped.");
            }
            if (row.progress_id > 0)
            {
                db.Execute(@"
                    INSERT INTO progress_migration_new_bezi
                        (progress_id, user_id, checkpoint, score, last_played, progress_percent, play_time)
                    VALUES (?, ?, ?, ?, ?, ?, ?);
                ", row.progress_id, row.user_id, row.checkpoint, row.score, row.last_played, row.progress_percent, row.play_time);
            }
            else
            {
                db.Execute(@"
                    INSERT INTO progress_migration_new_bezi
                        (user_id, checkpoint, score, last_played, progress_percent, play_time)
                    VALUES (?, ?, ?, ?, ?, ?);
                ", row.user_id, row.checkpoint, row.score, row.last_played, row.progress_percent, row.play_time);
            }
        }
        List<ProfileUserId> users = db.Query<ProfileUserId>("SELECT user_id FROM users;");
        foreach (ProfileUserId user in users)
        {
            if (!existingUserIds.Contains(user.user_id))
            {
                db.Execute(@"
                    INSERT INTO progress_migration_new_bezi (user_id, checkpoint, score, last_played, progress_percent, play_time)
                    VALUES (?, ?, 0, NULL, 0, 0);
                ", user.user_id, InitialProfileCheckpointId);
            }
        }
        db.Execute("DROP TABLE progress;");
        db.Execute("ALTER TABLE progress_migration_new_bezi RENAME TO progress;");
    }

    private void RebuildScenarioCompletionsForSchemaV1(List<LegacyScenarioCompletionMigrationRecord> completions)
    {
        db.Execute("DROP TABLE IF EXISTS scenario_completions_migration_new_bezi;");
        db.Execute(@"
            CREATE TABLE scenario_completions_migration_new_bezi
            (
                completion_id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL,
                scenario_id INTEGER NOT NULL,
                completed_at TEXT NOT NULL,
                UNIQUE (user_id, scenario_id),
                FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE,
                FOREIGN KEY (scenario_id) REFERENCES scenarios(scenario_id) ON DELETE CASCADE
            );
        ");
        HashSet<string> uniqueKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (LegacyScenarioCompletionMigrationRecord completion in completions)
        {
            int scenarioId;
            TryMapScenarioId(completion.scenario_id, out scenarioId);
            string key = completion.user_id + ":" + scenarioId;
            if (!uniqueKeys.Add(key))
            {
                throw new InvalidOperationException("Duplicate legacy scenario completion for profile " + completion.user_id + " and scenario " + scenarioId + ".");
            }
            if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ?;", completion.user_id) != 1)
            {
                throw new InvalidOperationException("Legacy scenario completion references missing user " + completion.user_id + ".");
            }
            if (completion.completion_id > 0)
            {
                db.Execute(@"
                    INSERT INTO scenario_completions_migration_new_bezi (completion_id, user_id, scenario_id, completed_at)
                    VALUES (?, ?, ?, ?);
                ", completion.completion_id, completion.user_id, scenarioId, completion.completed_at);
            }
            else
            {
                db.Execute(@"
                    INSERT INTO scenario_completions_migration_new_bezi (user_id, scenario_id, completed_at)
                    VALUES (?, ?, ?);
                ", completion.user_id, scenarioId, completion.completed_at);
            }
        }
        if (DoesTableExist(db, "scenario_completions"))
        {
            db.Execute("DROP TABLE scenario_completions;");
        }
        db.Execute("ALTER TABLE scenario_completions_migration_new_bezi RENAME TO scenario_completions;");
    }

    private void RebuildScenarioActionsForSchemaV1(List<LegacyScenarioActionMigrationRecord> actions)
    {
        db.Execute("DROP TABLE IF EXISTS scenario_actions_migration_new_bezi;");
        db.Execute(@"
            CREATE TABLE scenario_actions_migration_new_bezi
            (
                action_id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL,
                scenario_id INTEGER NOT NULL,
                player_action TEXT NOT NULL,
                is_correct INTEGER NOT NULL CHECK (is_correct IN (0, 1)),
                response_time REAL NOT NULL CHECK (response_time >= 0),
                UNIQUE (user_id, scenario_id),
                FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE,
                FOREIGN KEY (scenario_id) REFERENCES scenarios(scenario_id) ON DELETE CASCADE
            );
        ");
        HashSet<string> migratedKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (LegacyScenarioActionMigrationRecord action in actions)
        {
            int scenarioId;
            if (!TryMapScenarioId(action.scenario_id, out scenarioId) ||
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ?;", action.user_id) != 1 ||
                !migratedKeys.Add(action.user_id + ":" + scenarioId))
            {
                throw new InvalidOperationException(
                    "Legacy scenario action mapping is ambiguous or references a missing profile; source data was retained."
                );
            }

            string playerAction = action.action_name;
            int isCorrect = action.outcome_value;
            double responseTime = action.response_seconds;
            if (!action.is_current_shape)
            {
                isCorrect = string.Equals(action.outcome_name, "reported-email", StringComparison.Ordinal) ? 1 : 0;
                responseTime = action.response_time_ms / 1000d;
            }
            db.Execute(@"
                INSERT INTO scenario_actions_migration_new_bezi
                    (user_id, scenario_id, player_action, is_correct, response_time)
                VALUES (?, ?, ?, ?, ?);
            ", action.user_id, scenarioId, playerAction, isCorrect, responseTime);
        }
        if (DoesTableExist(db, "scenario_actions"))
        {
            db.Execute("DROP TABLE scenario_actions;");
        }
        db.Execute("ALTER TABLE scenario_actions_migration_new_bezi RENAME TO scenario_actions;");
    }

    private void MigrateAssessmentStorage()
    {
        bool hasAssessmentsTable = DoesTableExist(db, "assessments");
        bool hasAssessmentResponsesTable = DoesTableExist(db, "assessment_responses");
        bool hasDraftResponsesTable = DoesTableExist(db, "pre_test_draft_responses");
        bool assessmentSchemaIsCurrent = hasAssessmentsTable && IsAssessmentSchemaCurrent(db);
        bool needsAssessmentMigration = !assessmentSchemaIsCurrent ||
                                        hasAssessmentResponsesTable ||
                                        hasDraftResponsesTable;

        if (!needsAssessmentMigration)
        {
            return;
        }

        List<string> unexpectedAssessmentDependents = GetUnexpectedAssessmentDependents();
        if (unexpectedAssessmentDependents.Count > 0)
        {
            throw new InvalidOperationException(
                "Assessment migration stopped because other table(s) reference assessments: " +
                string.Join(", ", unexpectedAssessmentDependents.ToArray()) + "."
            );
        }

        string backupPath = null;
        bool hasAssessmentDataToBackUp = hasAssessmentsTable || hasAssessmentResponsesTable || hasDraftResponsesTable;
        if (hasAssessmentDataToBackUp)
        {
            backupPath = CreatePreMigrationDatabaseBackup(AssessmentSummaryBackupFileSuffix);
            if (string.IsNullOrEmpty(backupPath))
            {
                throw new InvalidOperationException(
                    "Could not create a pre-assessment-migration backup. Assessment data was not changed."
                );
            }
        }

        long previousAssessmentSequence = hasAssessmentsTable
            ? GetAutoincrementSequence(db, "assessments")
            : 0L;
        List<AssessmentMigrationRecord> existingAssessments = hasAssessmentsTable
            ? ReadAndValidateAssessmentRecords()
            : new List<AssessmentMigrationRecord>();
        List<PreTestDraftMigrationRecord> legacyDrafts = hasDraftResponsesTable
            ? ReadAndValidateLegacyPreTestDrafts()
            : new List<PreTestDraftMigrationRecord>();

        PersistAndVerifyLegacyDraftPreferences(legacyDrafts);

        db.RunInTransaction(() =>
        {
            db.Execute("DROP TABLE IF EXISTS assessment_responses;");

            if (!assessmentSchemaIsCurrent)
            {
                db.Execute("DROP TABLE IF EXISTS assessments_migration_new_bezi;");
                CreateAssessmentMigrationTable("assessments_migration_new_bezi");

                if (hasAssessmentsTable)
                {
                    db.Execute(@"
                        INSERT INTO assessments_migration_new_bezi
                        (
                            assessment_id,
                            user_id,
                            assessment_type,
                            score,
                            assessment_date
                        )
                        SELECT
                            assessment_id,
                            user_id,
                            assessment_type,
                            score,
                            assessment_date
                        FROM assessments;
                    ");
                    db.Execute("DROP TABLE assessments;");
                }

                db.Execute("ALTER TABLE assessments_migration_new_bezi RENAME TO assessments;");
                RestoreAutoincrementSequence(db, "assessments", previousAssessmentSequence);
            }

            if (hasDraftResponsesTable)
            {
                db.Execute("DROP TABLE pre_test_draft_responses;");
            }

            if (!IsAssessmentSchemaCurrent(db))
            {
                throw new InvalidOperationException(
                    "The migrated assessments table does not match the required schema."
                );
            }

            List<AssessmentMigrationRecord> migratedAssessments = db.Query<AssessmentMigrationRecord>(@"
                SELECT assessment_id, user_id, assessment_type, score, assessment_date
                FROM assessments
                ORDER BY assessment_id ASC;
            ");
            if (!AreAssessmentRecordsEqual(existingAssessments, migratedAssessments))
            {
                throw new InvalidOperationException(
                    "Assessment migration verification failed; the source assessment records were not preserved exactly."
                );
            }

            List<ForeignKeyCheckRecord> assessmentForeignKeyIssues = db.Query<ForeignKeyCheckRecord>(
                "PRAGMA foreign_key_check(assessments);"
            );
            if (assessmentForeignKeyIssues.Count > 0)
            {
                throw new InvalidOperationException(
                    "Assessment migration produced " + assessmentForeignKeyIssues.Count +
                    " foreign-key violation(s)."
                );
            }
        });

        Debug.Log(
            "Assessment storage migration completed. Preserved " + existingAssessments.Count +
            " assessment result(s) and transferred " + legacyDrafts.Count + " draft answer(s)."
        );
    }

    private List<AssessmentMigrationRecord> ReadAndValidateAssessmentRecords()
    {
        List<TableColumn> sourceColumns = db.Query<TableColumn>("PRAGMA table_info(assessments);");
        bool hasAttemptNoColumn = HasColumn(sourceColumns, "attempt_no");
        bool hasTotalQuestionsColumn = HasColumn(sourceColumns, "total_questions");
        string attemptNoSelection = hasAttemptNoColumn ? "attempt_no" : "NULL AS attempt_no";
        string totalQuestionsSelection = hasTotalQuestionsColumn ? "total_questions" : "NULL AS total_questions";
        List<LegacyAssessmentSourceRecord> sourceRecords = db.Query<LegacyAssessmentSourceRecord>(@"
            SELECT assessment_id, user_id, assessment_type, score, assessment_date, " +
            attemptNoSelection + ", " + totalQuestionsSelection + @"
            FROM assessments
            ORDER BY assessment_id ASC;
        ");
        List<AssessmentMigrationRecord> records = new List<AssessmentMigrationRecord>(sourceRecords.Count);
        HashSet<string> uniqueProfileTypes = new HashSet<string>(StringComparer.Ordinal);
        HashSet<int> assessmentIds = new HashSet<int>();

        foreach (LegacyAssessmentSourceRecord sourceRecord in sourceRecords)
        {
            AssessmentMigrationRecord record = new AssessmentMigrationRecord
            {
                assessment_id = sourceRecord.assessment_id,
                user_id = sourceRecord.user_id,
                assessment_type = sourceRecord.assessment_type,
                score = sourceRecord.score,
                assessment_date = sourceRecord.assessment_date
            };
            if (record.assessment_id <= 0 || !assessmentIds.Add(record.assessment_id))
            {
                throw new InvalidOperationException(
                    "Assessment migration stopped: invalid or duplicate assessment_id " + record.assessment_id + "."
                );
            }

            if (record.user_id <= 0 || db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM users WHERE user_id = ?;",
                    record.user_id) != 1)
            {
                throw new InvalidOperationException(
                    "Assessment migration stopped: assessment " + record.assessment_id +
                    " references missing profile " + record.user_id + "."
                );
            }

            if (record.assessment_type != "PRE_TEST" && record.assessment_type != "POST_TEST")
            {
                throw new InvalidOperationException(
                    "Assessment migration stopped: assessment " + record.assessment_id +
                    " has unsupported type '" + record.assessment_type + "'."
                );
            }

            if ((hasAttemptNoColumn && sourceRecord.attempt_no != 1) ||
                (hasTotalQuestionsColumn && sourceRecord.total_questions != PreTestQuestionCount))
            {
                throw new InvalidOperationException(
                    "Assessment migration stopped: assessment " + record.assessment_id +
                    " has legacy attempt_no/total_questions values that conflict with the one-attempt, ten-question policy."
                );
            }

            if (record.score < 0 || record.score > PreTestQuestionCount ||
                string.IsNullOrEmpty(record.assessment_date))
            {
                throw new InvalidOperationException(
                    "Assessment migration stopped: assessment " + record.assessment_id +
                    " has a score outside 0.." + PreTestQuestionCount + " or a missing assessment_date."
                );
            }

            string uniqueKey = record.user_id + ":" + record.assessment_type;
            if (!uniqueProfileTypes.Add(uniqueKey))
            {
                throw new InvalidOperationException(
                    "Assessment migration stopped: profile " + record.user_id +
                    " has multiple " + record.assessment_type + " results. Resolve duplicates before retrying."
                );
            }

            records.Add(record);
        }

        return records;
    }




    private List<PreTestDraftMigrationRecord> ReadAndValidateLegacyPreTestDrafts()
    {
        List<LegacyPreTestDraftRecord> sourceDrafts = db.Query<LegacyPreTestDraftRecord>(@"
            SELECT user_id, question_id, selected_option
            FROM pre_test_draft_responses
            ORDER BY user_id ASC, question_id ASC;
        ");
        Dictionary<string, int> answerByPreferenceKey = new Dictionary<string, int>(StringComparer.Ordinal);
        List<PreTestDraftMigrationRecord> validDrafts = new List<PreTestDraftMigrationRecord>();

        foreach (LegacyPreTestDraftRecord draft in sourceDrafts)
        {
            string normalizedQuestionId;
            if (draft.user_id <= 0 ||
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ?;", draft.user_id) != 1 ||
                !TryNormalizePreTestQuestionId(draft.question_id, out normalizedQuestionId, out _))
            {
                throw new InvalidOperationException(
                    "Draft migration stopped: a legacy draft has an invalid profile ID or question ID."
                );
            }

            int selectedOptionIndex;
            if (!TryGetPreTestOptionIndex(draft.selected_option, out selectedOptionIndex))
            {
                throw new InvalidOperationException(
                    "Draft migration stopped: profile " + draft.user_id + " question " +
                    normalizedQuestionId + " has an invalid selected option."
                );
            }

            string preferenceKey = CreatePreTestDraftPreferenceKey(draft.user_id, normalizedQuestionId);
            if (PlayerPrefs.HasKey(preferenceKey))
            {
                int existingValue = PlayerPrefs.GetInt(preferenceKey, -1);
                if (existingValue < 0 || existingValue >= 4 || existingValue != selectedOptionIndex)
                {
                    throw new InvalidOperationException(
                        "Draft migration stopped: PlayerPrefs conflicts with SQLite for profile " +
                        draft.user_id + " question " + normalizedQuestionId + ". The SQLite draft table was retained."
                    );
                }
            }

            int priorValue;
            if (answerByPreferenceKey.TryGetValue(preferenceKey, out priorValue))
            {
                if (priorValue != selectedOptionIndex)
                {
                    throw new InvalidOperationException(
                        "Draft migration stopped: conflicting legacy answers exist for profile " +
                        draft.user_id + " question " + normalizedQuestionId + "."
                    );
                }

                continue;
            }

            answerByPreferenceKey.Add(preferenceKey, selectedOptionIndex);
            validDrafts.Add(new PreTestDraftMigrationRecord
            {
                user_id = draft.user_id,
                question_id = normalizedQuestionId,
                selected_option = selectedOptionIndex
            });
        }

        return validDrafts;
    }

    private static void PersistAndVerifyLegacyDraftPreferences(List<PreTestDraftMigrationRecord> drafts)
    {
        foreach (PreTestDraftMigrationRecord draft in drafts)
        {
            string preferenceKey = CreatePreTestDraftPreferenceKey(draft.user_id, draft.question_id);
            if (!PlayerPrefs.HasKey(preferenceKey))
            {
                PlayerPrefs.SetInt(preferenceKey, draft.selected_option);
            }
        }

        if (drafts.Count == 0)
        {
            return;
        }

        PlayerPrefs.Save();
        foreach (PreTestDraftMigrationRecord draft in drafts)
        {
            string preferenceKey = CreatePreTestDraftPreferenceKey(draft.user_id, draft.question_id);
            if (!PlayerPrefs.HasKey(preferenceKey) ||
                PlayerPrefs.GetInt(preferenceKey, -1) != draft.selected_option)
            {
                throw new InvalidOperationException(
                    "Draft migration stopped: PlayerPrefs did not persist profile " +
                    draft.user_id + " question " + draft.question_id + ". The SQLite draft table was retained."
                );
            }
        }
    }

    private static bool AreAssessmentRecordsEqual(
        List<AssessmentMigrationRecord> expected,
        List<AssessmentMigrationRecord> actual)
    {
        if (expected.Count != actual.Count)
        {
            return false;
        }

        for (int index = 0; index < expected.Count; index++)
        {
            AssessmentMigrationRecord expectedRecord = expected[index];
            AssessmentMigrationRecord actualRecord = actual[index];
            if (expectedRecord.assessment_id != actualRecord.assessment_id ||
                expectedRecord.user_id != actualRecord.user_id ||
                expectedRecord.assessment_type != actualRecord.assessment_type ||
                expectedRecord.score != actualRecord.score ||
                expectedRecord.assessment_date != actualRecord.assessment_date)
            {
                return false;
            }
        }

        return true;
    }

    private static bool DoesTableExist(SQLiteConnection connection, string tableName)
    {
        return connection.ExecuteScalar<int>(@"
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE type = 'table' AND name = ?;
        ", tableName) == 1;
    }

    private List<string> GetUnexpectedAssessmentDependents()
    {
        List<string> unexpectedDependents = new List<string>();
        List<SqliteTableName> tables = db.Query<SqliteTableName>(@"
            SELECT name
            FROM sqlite_master
            WHERE type = 'table'
                AND name NOT LIKE 'sqlite_%'
            ORDER BY name ASC;
        ");

        foreach (SqliteTableName table in tables)
        {
            if (table.name == "assessments")
            {
                continue;
            }

            string escapedTableName = table.name.Replace("\"", "\"\"");
            List<ForeignKeyDefinition> foreignKeys = db.Query<ForeignKeyDefinition>(
                "PRAGMA foreign_key_list(\"" + escapedTableName + "\");");
            foreach (ForeignKeyDefinition foreignKey in foreignKeys)
            {
                if (foreignKey.table == "assessments" && table.name != "assessment_responses")
                {
                    unexpectedDependents.Add(table.name);
                    break;
                }
            }
        }

        return unexpectedDependents;
    }

    private static long GetAutoincrementSequence(SQLiteConnection connection, string tableName)
    {
        if (!DoesTableExist(connection, "sqlite_sequence"))
        {
            return 0L;
        }

        return connection.ExecuteScalar<long>(@"
            SELECT COALESCE((SELECT seq FROM sqlite_sequence WHERE name = ? LIMIT 1), 0);
        ", tableName);
    }

    private static void RestoreAutoincrementSequence(
        SQLiteConnection connection,
        string tableName,
        long previousSequence)
    {
        long maximumId = connection.ExecuteScalar<long>(
            "SELECT COALESCE(MAX(assessment_id), 0) FROM assessments;");
        long preservedSequence = Math.Max(previousSequence, maximumId);
        int updatedRows = connection.Execute(
            "UPDATE sqlite_sequence SET seq = ? WHERE name = ?;",
            preservedSequence,
            tableName);
        if (updatedRows == 0 && preservedSequence > 0)
        {
            connection.Execute(
                "INSERT INTO sqlite_sequence (name, seq) VALUES (?, ?);",
                tableName,
                preservedSequence);
        }
    }

    private static bool IsAssessmentSchemaCurrent(SQLiteConnection connection)
    {
        if (!DoesTableExist(connection, "assessments"))
        {
            return false;
        }

        string[] requiredColumnNames =
        {
            "assessment_id",
            "user_id",
            "assessment_type",
            "score",
            "assessment_date"
        };
        string[] requiredColumnTypes =
        {
            "INTEGER",
            "INTEGER",
            "TEXT",
            "INTEGER",
            "TEXT"
        };
        List<TableColumn> columns = connection.Query<TableColumn>("PRAGMA table_info(assessments);");
        if (columns.Count != requiredColumnNames.Length)
        {
            return false;
        }

        for (int index = 0; index < requiredColumnNames.Length; index++)
        {
            if (columns[index].name != requiredColumnNames[index] ||
                !string.Equals(columns[index].type, requiredColumnTypes[index], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (columns[0].pk != 1 || columns[1].notnull != 1 || columns[2].notnull != 1 ||
            columns[3].notnull != 1 || columns[4].notnull != 1)
        {
            return false;
        }

        List<ForeignKeyDefinition> foreignKeys = connection.Query<ForeignKeyDefinition>(
            "PRAGMA foreign_key_list(assessments);");
        if (foreignKeys.Count != 1 || foreignKeys[0].table != "users" ||
            foreignKeys[0].from != "user_id" || foreignKeys[0].to != "user_id" ||
            foreignKeys[0].on_delete != "CASCADE")
        {
            return false;
        }

        List<AssessmentTableDefinition> definitions = connection.Query<AssessmentTableDefinition>(@"
            SELECT sql
            FROM sqlite_master
            WHERE type = 'table' AND name = 'assessments';
        ");
        if (definitions.Count != 1 || string.IsNullOrEmpty(definitions[0].sql))
        {
            return false;
        }

        string compactSql = RemoveSqlWhitespace(definitions[0].sql).ToLowerInvariant();
        return compactSql.Contains("assessment_idintegerprimarykeyautoincrement") &&
               compactSql.Contains("check(assessment_typein('pre_test','post_test'))") &&
               compactSql.Contains("check(scorebetween0and10)") &&
               compactSql.Contains("unique(user_id,assessment_type)");
    }

    private static string RemoveSqlWhitespace(string sql)
    {
        System.Text.StringBuilder compact = new System.Text.StringBuilder(sql.Length);
        foreach (char character in sql)
        {
            if (!char.IsWhiteSpace(character))
            {
                compact.Append(character);
            }
        }

        return compact.ToString();
    }

    private void CreateAssessmentMigrationTable(string tableName)
    {
        if (tableName != "assessments" && tableName != "assessments_migration_new_bezi")
        {
            throw new ArgumentException("Unsupported assessment table name.", "tableName");
        }

        db.Execute(@"
            CREATE TABLE " + tableName + @"
            (
                assessment_id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL,
                assessment_type TEXT NOT NULL CHECK (assessment_type IN ('PRE_TEST', 'POST_TEST')),
                score INTEGER NOT NULL CHECK (score BETWEEN 0 AND 10),
                assessment_date TEXT NOT NULL,
                FOREIGN KEY (user_id)
                    REFERENCES users(user_id)
                    ON DELETE CASCADE,
                UNIQUE (user_id, assessment_type)
            );
        ");
    }






    private string CreatePreMigrationDatabaseBackup(string backupFileSuffix = MigrationBackupFileSuffix)
    {
        if (!File.Exists(databasePath) || db == null)
        {
            return null;
        }

        List<SqliteWalCheckpointResult> checkpointResults = db.Query<SqliteWalCheckpointResult>(
            "PRAGMA wal_checkpoint(FULL);");
        if (checkpointResults.Count != 1 || checkpointResults[0].busy != 0)
        {
            throw new InvalidOperationException("Could not checkpoint the SQLite write-ahead log before creating the migration backup.");
        }

        db.Close();
        db = null;

        string backupPath = databasePath + "." + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + backupFileSuffix;
        try
        {
            File.Copy(databasePath, backupPath, false);
        }
        finally
        {
            db = new SQLiteConnection(databasePath);
            db.Execute("PRAGMA foreign_keys = ON;");
        }

        Debug.Log("Created pre-migration database backup: " + backupPath);
        return backupPath;
    }

    private void RestoreDatabaseFromBackup(string backupPath)
    {
        if (string.IsNullOrEmpty(backupPath) || !File.Exists(backupPath))
        {
            throw new InvalidOperationException("The pre-migration database backup is missing; automatic rollback is unavailable.");
        }

        if (db != null)
        {
            db.Close();
            db = null;
        }

        DeleteDatabaseFileAndSidecars(databasePath);
        File.Copy(backupPath, databasePath, false);
        db = new SQLiteConnection(databasePath);
        db.Execute("PRAGMA foreign_keys = ON;");
        Debug.Log("Restored the database from pre-migration backup: " + backupPath);
    }

    private static List<TableColumn> GetUsersTableColumns(SQLiteConnection connection)
    {
        return connection.Query<TableColumn>("PRAGMA table_info(users);");
    }

    private static bool IsUsersTableSchemaCurrent(SQLiteConnection connection, List<TableColumn> columns)
    {
        string[] requiredColumnNames = { "user_id", "nickname", "created_at", "slot_no", "status" };
        if (columns == null || columns.Count != requiredColumnNames.Length)
        {
            return false;
        }

        for (int index = 0; index < requiredColumnNames.Length; index++)
        {
            if (columns[index].name != requiredColumnNames[index])
            {
                return false;
            }
        }

        TableColumn userIdColumn = columns[0];
        TableColumn nicknameColumn = columns[1];
        TableColumn createdAtColumn = columns[2];
        TableColumn slotNoColumn = columns[3];
        TableColumn statusColumn = columns[4];
        if (userIdColumn.type != "INTEGER" || userIdColumn.pk != 1 ||
            nicknameColumn.type != "TEXT" || nicknameColumn.notnull != 1 ||
            createdAtColumn.type != "TEXT" || createdAtColumn.notnull != 1 ||
            slotNoColumn.type != "INTEGER" || slotNoColumn.notnull != 1 ||
            statusColumn.type != "INTEGER" || statusColumn.notnull != 1 ||
            statusColumn.dflt_value != "1" ||
            connection.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE status IS NULL OR status NOT IN (0, 1);") != 0)
        {
            return false;
        }

        string createSql = connection.ExecuteScalar<string>(@"
            SELECT sql
            FROM sqlite_master
            WHERE type = 'table' AND name = 'users'
            LIMIT 1;
        ");
        if (string.IsNullOrEmpty(createSql))
        {
            return false;
        }

        string normalizedSql = RemoveSqlWhitespace(createSql).ToUpperInvariant();
        if (!normalizedSql.Contains("USER_IDINTEGERPRIMARYKEYAUTOINCREMENT") ||
            !normalizedSql.Contains("NICKNAMETEXTNOTNULL") ||
            !normalizedSql.Contains("CREATED_ATTEXTNOTNULL") ||
            !normalizedSql.Contains("SLOT_NOINTEGERNOTNULLCHECK(SLOT_NOBETWEEN1AND3)") ||
            !normalizedSql.Contains("STATUSINTEGERNOTNULLDEFAULT1") ||
            normalizedSql.Contains("NICKNAMETEXTNOTNULLUNIQUE") ||
            normalizedSql.Contains("SLOT_NOINTEGERNOTNULLUNIQUE"))
        {
            return false;
        }

        List<UserIndexDefinition> indexes = connection.Query<UserIndexDefinition>("PRAGMA index_list(users);");
        if (indexes.Count != 2)
        {
            return false;
        }

        bool hasActiveSlotIndex = false;
        bool hasActiveNicknameIndex = false;
        foreach (UserIndexDefinition index in indexes)
        {
            if (index.unique != 1 || index.partial != 1 || index.origin != "c")
            {
                return false;
            }

            string indexSql = connection.ExecuteScalar<string>(
                "SELECT sql FROM sqlite_master WHERE type = 'index' AND name = ? LIMIT 1;",
                index.name);
            indexSql = RemoveSqlWhitespace(indexSql ?? string.Empty).ToUpperInvariant();
            if (index.name == "idx_users_active_slot_no_unique" &&
                indexSql == "CREATEUNIQUEINDEXIDX_USERS_ACTIVE_SLOT_NO_UNIQUEONUSERS(SLOT_NO)WHERESTATUS=1")
            {
                hasActiveSlotIndex = true;
            }
            else if (index.name == "idx_users_active_nickname_unique" &&
                indexSql == "CREATEUNIQUEINDEXIDX_USERS_ACTIVE_NICKNAME_UNIQUEONUSERS(NICKNAME)WHERESTATUS=1")
            {
                hasActiveNicknameIndex = true;
            }
            else
            {
                return false;
            }
        }

        return hasActiveSlotIndex && hasActiveNicknameIndex;
    }

    private static string CreateGameStatePreferenceKey(string stateName, int userId)
    {
        return GameStatePreferencePrefix + stateName + "." + userId;
    }

    private static string CreateScenarioEmailReadPreferenceKey(int userId, string scenarioId)
    {
        return ScenarioEmailReadPreferencePrefix + userId + "." + scenarioId.Trim();
    }

    private static string CreateMessageWorkItemReadPreferenceKey(int userId)
    {
        return MessageWorkItemReadPreferencePrefix + userId;
    }

    private static string CreateMessageScenarioPreferenceKey(string prefix, int userId)
    {
        return prefix + userId;
    }

    private static string CreateEmailScenarioPreferenceKey(int userId)
    {
        return EmailScenarioFeedbackDismissedPreferencePrefix + userId;
    }

    private static string CreateProfileRunGenerationPreferenceKey(int userId)
    {
        return ProfileRunGenerationPreferencePrefix + userId;
    }

    private static string CreateProfileRunActivePreferenceKey(int userId)
    {
        return ProfileRunActivePreferencePrefix + userId;
    }

    private void StartProfileRun(int userId)
    {
        int previousGeneration = PlayerPrefs.GetInt(CreateProfileRunGenerationPreferenceKey(userId), 0);
        if (previousGeneration == int.MaxValue)
        {
            throw new InvalidOperationException("Profile run generation is exhausted for user " + userId + ".");
        }
        CurrentRunId = previousGeneration + 1;
        PlayerPrefs.SetInt(CreateProfileRunGenerationPreferenceKey(userId), CurrentRunId);
        PlayerPrefs.SetInt(CreateProfileRunActivePreferenceKey(userId), 1);
        PlayerPrefs.Save();
        if (!IsCurrentProfileRun(userId, CurrentRunId))
        {
            throw new InvalidOperationException("Could not verify the new profile run marker.");
        }
    }

    private void CloseCurrentProfileRun()
    {
        if (CurrentUserId > 0)
        {
            PlayerPrefs.SetInt(CreateProfileRunActivePreferenceKey(CurrentUserId), 0);
            PlayerPrefs.Save();
        }
        CurrentRunId = 0;
    }

    public bool IsCurrentProfileRun(int userId, int runId)
    {
        return db != null && userId > 0 && runId > 0 && CurrentUserId == userId && CurrentRunId == runId &&
               PlayerPrefs.GetInt(CreateProfileRunGenerationPreferenceKey(userId), 0) == runId &&
               PlayerPrefs.GetInt(CreateProfileRunActivePreferenceKey(userId), 0) == 1 &&
               db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ? AND status = 1;", userId) == 1;
    }

    private static string CreateMigrationConflictResolutionKey(string stateName, int userId)
    {
        return GameStatePreferencePrefix + "MigrationResolution." + stateName + "." + userId;
    }

    private static int GetMigrationConflictResolution(string stateName, int userId)
    {
        return PlayerPrefs.GetInt(CreateMigrationConflictResolutionKey(stateName, userId), 0);
    }

    private static int NormalizeBooleanPreference(int value)
    {
        return value == 0 ? 0 : 1;
    }

    private static bool HasColumn(List<TableColumn> columns, string columnName)
    {
        if (columns == null)
        {
            return false;
        }

        foreach (TableColumn column in columns)
        {
            if (column.name == columnName)
            {
                return true;
            }
        }

        return false;
    }



    private bool MigrateLegacyUserGameStateToPlayerPrefs()
    {
        List<TableColumn> columns = GetUsersTableColumns(db);
        List<UserMigrationSnapshot> profiles = ReadUserMigrationSnapshots(db, columns);
        bool hasLegacyStateColumn = false;

        foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
        {
            hasLegacyStateColumn |= HasColumn(columns, definition.LegacyColumnName);
        }

        if (!hasLegacyStateColumn)
        {
            return true;
        }

        bool hasConflicts = false;
        foreach (UserMigrationSnapshot profile in profiles)
        {
            foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
            {
                if (!HasColumn(columns, definition.LegacyColumnName))
                {
                    continue;
                }

                int databaseValue = NormalizeBooleanPreference(GetSnapshotStateValue(profile, definition));
                string preferenceKey = CreateGameStatePreferenceKey(definition.StateName, profile.user_id);
                int resolution = GetMigrationConflictResolution(definition.StateName, profile.user_id);
                if (PlayerPrefs.HasKey(preferenceKey) && PlayerPrefs.GetInt(preferenceKey) != databaseValue && resolution == 0)
                {
                    Debug.LogError(
                        "PlayerPrefs migration conflict for profile " + profile.user_id +
                        ", state key " + preferenceKey +
                        ". The SQLite value " + databaseValue + " was preserved; resolve the conflict explicitly before migration."
                    );
                    hasConflicts = true;
                }
            }
        }

        if (hasConflicts)
        {
            return false;
        }

        foreach (UserMigrationSnapshot profile in profiles)
        {
            foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
            {
                if (!HasColumn(columns, definition.LegacyColumnName))
                {
                    continue;
                }

                string preferenceKey = CreateGameStatePreferenceKey(definition.StateName, profile.user_id);
                int databaseValue = NormalizeBooleanPreference(GetSnapshotStateValue(profile, definition));
                int resolution = GetMigrationConflictResolution(definition.StateName, profile.user_id);
                if (!PlayerPrefs.HasKey(preferenceKey) || resolution == 1)
                {
                    PlayerPrefs.SetInt(preferenceKey, databaseValue);
                }
            }
        }

        PlayerPrefs.Save();
        foreach (UserMigrationSnapshot profile in profiles)
        {
            foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
            {
                if (!HasColumn(columns, definition.LegacyColumnName))
                {
                    continue;
                }

                string preferenceKey = CreateGameStatePreferenceKey(definition.StateName, profile.user_id);
                int databaseValue = NormalizeBooleanPreference(GetSnapshotStateValue(profile, definition));
                int resolution = GetMigrationConflictResolution(definition.StateName, profile.user_id);
                int expectedPreferenceValue = resolution == 2
                    ? NormalizeBooleanPreference(PlayerPrefs.GetInt(preferenceKey, 0))
                    : databaseValue;
                if (!PlayerPrefs.HasKey(preferenceKey) || PlayerPrefs.GetInt(preferenceKey) != expectedPreferenceValue)
                {
                    Debug.LogError(
                        "PlayerPrefs migration verification failed for profile " + profile.user_id +
                        ", state key " + preferenceKey + ". The legacy SQLite value remains available."
                    );
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Explicitly resolves a legacy database/PlayerPrefs mismatch for one profile state.</summary>
    /// <param name="userId">The profile's stable SQLite user ID.</param>
    /// <param name="stateName">One of TutorialCompleted, CutsceneCompleted, PreTestFreshStartResetV1, PreTestToastShown, or TutorialToastShown.</param>
    /// <param name="useDatabaseValue">True to choose the preserved SQLite value; false to keep the existing PlayerPrefs value.</param>
    /// <returns>True when the chosen 0/1 value is saved and verified.</returns>
    public bool ResolveGameStatePreferenceConflict(int userId, string stateName, bool useDatabaseValue)
    {
        if (db == null || userId <= 0 || string.IsNullOrEmpty(stateName))
        {
            Debug.LogError("Cannot resolve a game-state preference conflict without an open database, valid user ID, and state name.");
            return false;
        }

        GameStateMigrationDefinition selectedDefinition = null;
        foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
        {
            if (definition.StateName == stateName)
            {
                selectedDefinition = definition;
                break;
            }
        }

        if (selectedDefinition == null)
        {
            Debug.LogError("Unknown profile game-state key name: " + stateName);
            return false;
        }

        List<TableColumn> columns = GetUsersTableColumns(db);
        if (!HasColumn(columns, selectedDefinition.LegacyColumnName))
        {
            Debug.LogError("The legacy SQLite state is unavailable for profile " + userId + ", state " + stateName + ".");
            return false;
        }

        List<UserMigrationSnapshot> profiles = ReadUserMigrationSnapshots(db, columns);
        UserMigrationSnapshot profile = null;
        foreach (UserMigrationSnapshot candidate in profiles)
        {
            if (candidate.user_id == userId)
            {
                profile = candidate;
                break;
            }
        }

        if (profile == null)
        {
            Debug.LogError("No legacy profile exists for user ID " + userId + ".");
            return false;
        }

        string preferenceKey = CreateGameStatePreferenceKey(selectedDefinition.StateName, userId);
        if (!PlayerPrefs.HasKey(preferenceKey))
        {
            Debug.LogError("No conflicting PlayerPrefs value exists for profile " + userId + ", state key " + preferenceKey + ".");
            return false;
        }

        int databaseValue = NormalizeBooleanPreference(GetSnapshotStateValue(profile, selectedDefinition));
        int existingPreferenceValue = PlayerPrefs.GetInt(preferenceKey);
        int resolvedValue = useDatabaseValue
            ? databaseValue
            : NormalizeBooleanPreference(existingPreferenceValue);

        PlayerPrefs.SetInt(preferenceKey, resolvedValue);
        PlayerPrefs.SetInt(
            CreateMigrationConflictResolutionKey(selectedDefinition.StateName, userId),
            useDatabaseValue ? 1 : 2);
        PlayerPrefs.Save();
        bool verified = PlayerPrefs.HasKey(preferenceKey) && PlayerPrefs.GetInt(preferenceKey) == resolvedValue;
        if (verified)
        {
            Debug.Log(
                "Explicitly resolved profile " + userId + ", state key " + preferenceKey +
                " using " + (useDatabaseValue ? "the preserved SQLite value." : "the existing PlayerPrefs value.")
            );
        }
        else
        {
            Debug.LogError("Could not verify the resolved PlayerPrefs value for profile " + userId + ", state key " + preferenceKey + ".");
        }

        return verified;
    }

    private static List<UserMigrationSnapshot> ReadUserMigrationSnapshots(
        SQLiteConnection connection,
        List<TableColumn> columns)
    {
        bool hasSlotIndex = HasColumn(columns, "slot_index");
        bool hasSlotNo = HasColumn(columns, "slot_no");
        bool hasStatus = HasColumn(columns, "status");
        if (hasStatus && connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM users WHERE status IS NULL OR typeof(status) != 'integer' OR status NOT IN (0, 1);") > 0)
        {
            throw new InvalidOperationException("The users table contains a null or non-integer profile status that cannot be preserved safely.");
        }
        string slotExpression = hasSlotNo
            ? "slot_no"
            : (hasSlotIndex ? "slot_index" : "NULL");
        string statusExpression = hasStatus ? "status" : "1";

        List<string> selectExpressions = new List<string>
        {
            "user_id",
            "nickname",
            "created_at",
            slotExpression + " AS slot_value",
            statusExpression + " AS status_value"
        };
        foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
        {
            string stateExpression = HasColumn(columns, definition.LegacyColumnName)
                ? "COALESCE(" + definition.LegacyColumnName + ", 0)"
                : "0";
            selectExpressions.Add(stateExpression + " AS " + definition.SnapshotValueAlias);
        }

        string query = "SELECT " + string.Join(", ", selectExpressions.ToArray()) +
                       " FROM users ORDER BY user_id ASC;";
        return connection.Query<UserMigrationSnapshot>(query);
    }

    private static int GetSnapshotStateValue(
        UserMigrationSnapshot profile,
        GameStateMigrationDefinition definition)
    {
        switch (definition.SnapshotValueAlias)
        {
            case "desktop_tutorial_completed_value":
                return profile.desktop_tutorial_completed_value;
            case "intro_cutscene_completed_value":
                return profile.intro_cutscene_completed_value;
            case "pre_test_fresh_start_reset_v1_value":
                return profile.pre_test_fresh_start_reset_v1_value;
            case "post_tutorial_save_toast_shown_value":
                return profile.post_tutorial_save_toast_shown_value;
            case "desktop_tutorial_save_toast_shown_value":
                return profile.desktop_tutorial_save_toast_shown_value;
            default:
                throw new InvalidOperationException("Unknown game-state migration value alias: " + definition.SnapshotValueAlias);
        }
    }

    private static bool AssignAndValidateMigrationSlots(List<UserMigrationSnapshot> profiles)
    {
        HashSet<int> occupiedActiveSlots = new HashSet<int>();
        HashSet<string> activeNicknames = new HashSet<string>(StringComparer.Ordinal);
        int activeProfileCount = 0;
        foreach (UserMigrationSnapshot profile in profiles)
        {
            if (profile.status_value != 1)
            {
                continue;
            }

            activeProfileCount++;
            if (!activeNicknames.Add(profile.nickname))
            {
                Debug.LogError("Cannot migrate users: active profiles have duplicate nickname '" + profile.nickname + "'.");
                return false;
            }
        }
        if (activeProfileCount > 3)
        {
            Debug.LogError("Cannot migrate users: more than three active profiles exist.");
            return false;
        }

        foreach (UserMigrationSnapshot profile in profiles)
        {
            if (!profile.slot_value.HasValue)
            {
                continue;
            }

            int slotNo = profile.slot_value.Value;
            if (slotNo < 1 || slotNo > 3)
            {
                Debug.LogError("Cannot migrate users: profile " + profile.user_id + " has an invalid slot assignment " + slotNo + ".");
                return false;
            }
            if (profile.status_value == 1 && !occupiedActiveSlots.Add(slotNo))
            {
                Debug.LogError("Cannot migrate users: active profiles have duplicate slot assignment " + slotNo + ".");
                return false;
            }
        }

        foreach (UserMigrationSnapshot profile in profiles)
        {
            if (profile.slot_value.HasValue)
            {
                continue;
            }

            if (profile.status_value != 1)
            {
                profile.slot_value = 1;
                continue;
            }

            int availableSlot = 1;
            while (availableSlot <= 3 && occupiedActiveSlots.Contains(availableSlot))
            {
                availableSlot++;
            }
            if (availableSlot > 3)
            {
                Debug.LogError("Cannot migrate users: no free slot remains for active profile " + profile.user_id + ".");
                return false;
            }

            profile.slot_value = availableSlot;
            occupiedActiveSlots.Add(availableSlot);
        }

        return true;
    }

    private bool MigrateUsersToProfileSchema()
    {
        List<TableColumn> columns = GetUsersTableColumns(db);
        List<UserMigrationSnapshot> profiles = ReadUserMigrationSnapshots(db, columns);
        List<string> foreignKeyDefinitions = GetForeignKeyDefinitions(db);
        Dictionary<string, long> tableRowCounts = GetDatabaseTableRowCounts(db);
        long expectedUserIdSequence = Math.Max(GetUserIdSequence(db), GetMaximumProfileId(profiles));
        if (!AssignAndValidateMigrationSlots(profiles))
        {
            return false;
        }

        try
        {
            RebuildUsersTable(db, profiles);
            if (!ValidateMigratedUsersTable(db, profiles))
            {
                return false;
            }

            if (GetUserIdSequence(db) != expectedUserIdSequence)
            {
                Debug.LogError("The live users migration did not preserve the SQLite AUTOINCREMENT sequence.");
                return false;
            }

            if (!AreForeignKeyDefinitionsIntact(db, foreignKeyDefinitions))
            {
                return false;
            }

            if (!AreTableRowCountsEqual(tableRowCounts, GetDatabaseTableRowCounts(db)))
            {
                Debug.LogError("The live users migration changed one or more database table row counts.");
                return false;
            }

            ClearMigrationConflictResolutionMarkers(profiles);
            Debug.Log("Migrated users to the five-column active-profile slot_no schema.");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to rebuild the users table:\n" + ex);
            return false;
        }
    }

    private static void RebuildUsersTable(
        SQLiteConnection connection,
        List<UserMigrationSnapshot> profiles)
    {
        connection.Execute("PRAGMA foreign_keys = OFF;");
        long previousUserIdSequence = GetUserIdSequence(connection);
        try
        {
            connection.RunInTransaction(() =>
            {
                connection.Execute("DROP TABLE IF EXISTS users_migration_new_bezi;");
                connection.Execute(@"
                    CREATE TABLE users_migration_new_bezi
                    (
                        user_id INTEGER PRIMARY KEY AUTOINCREMENT,
                        nickname TEXT NOT NULL,
                        created_at TEXT NOT NULL,
                        slot_no INTEGER NOT NULL CHECK (slot_no BETWEEN 1 AND 3),
                        status INTEGER NOT NULL DEFAULT 1
                    );
                ");

                foreach (UserMigrationSnapshot profile in profiles)
                {
                    if (!profile.slot_value.HasValue)
                    {
                        throw new InvalidOperationException("Profile " + profile.user_id + " has no slot number during migration.");
                    }

                    connection.Execute(@"
                        INSERT INTO users_migration_new_bezi (user_id, nickname, created_at, slot_no, status)
                        VALUES (?, ?, ?, ?, ?);
                    ", profile.user_id, profile.nickname, profile.created_at, profile.slot_value.Value, profile.status_value);
                }

                connection.Execute("DROP TABLE users;");
                connection.Execute("ALTER TABLE users_migration_new_bezi RENAME TO users;");
                CreateUsersIndexes(connection);
                RestoreUserIdSequence(connection, previousUserIdSequence, profiles);
            });
        }
        finally
        {
            connection.Execute("PRAGMA foreign_keys = ON;");
        }
    }

    private static long GetUserIdSequence(SQLiteConnection connection)
    {
        int sequenceTableExists = connection.ExecuteScalar<int>(@"
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE type = 'table' AND name = 'sqlite_sequence';
        ");
        if (sequenceTableExists == 0)
        {
            return 0L;
        }

        return connection.ExecuteScalar<long>(@"
            SELECT COALESCE((SELECT seq FROM sqlite_sequence WHERE name = 'users' LIMIT 1), 0);
        ");
    }

    private static void RestoreUserIdSequence(
        SQLiteConnection connection,
        long previousSequence,
        List<UserMigrationSnapshot> profiles)
    {
        long preservedSequence = Math.Max(previousSequence, GetMaximumProfileId(profiles));
        int updatedRows = connection.Execute(
            "UPDATE sqlite_sequence SET seq = ? WHERE name = 'users';",
            preservedSequence);
        if (updatedRows == 0 && preservedSequence > 0)
        {
            connection.Execute(
                "INSERT INTO sqlite_sequence (name, seq) VALUES ('users', ?);",
                preservedSequence);
        }
    }

    private static long GetMaximumProfileId(List<UserMigrationSnapshot> profiles)
    {
        long maximumProfileId = 0L;
        foreach (UserMigrationSnapshot profile in profiles)
        {
            if (profile.user_id > maximumProfileId)
            {
                maximumProfileId = profile.user_id;
            }
        }

        return maximumProfileId;
    }

    private static bool ValidateMigratedUsersTable(
        SQLiteConnection connection,
        List<UserMigrationSnapshot> expectedProfiles)
    {
        if (!IsUsersTableSchemaCurrent(connection, GetUsersTableColumns(connection)))
        {
            Debug.LogError("Migrated users table does not have exactly the required schema and constraints.");
            return false;
        }

        List<UserMigrationSnapshot> actualProfiles = ReadUserMigrationSnapshots(
            connection,
            GetUsersTableColumns(connection));
        if (actualProfiles.Count != expectedProfiles.Count)
        {
            Debug.LogError("Migrated users table has a different profile count than its source.");
            return false;
        }

        for (int index = 0; index < expectedProfiles.Count; index++)
        {
            UserMigrationSnapshot expected = expectedProfiles[index];
            UserMigrationSnapshot actual = actualProfiles[index];
            if (expected.user_id != actual.user_id || expected.nickname != actual.nickname ||
                expected.created_at != actual.created_at || expected.slot_value != actual.slot_value ||
                expected.status_value != actual.status_value)
            {
                Debug.LogError("Migrated profile data mismatch for user ID " + expected.user_id + ".");
                return false;
            }
        }

        List<ForeignKeyCheckRecord> violations = connection.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
        if (violations.Count > 0)
        {
            Debug.LogError("Foreign-key validation found " + violations.Count + " violation(s) after users migration.");
            return false;
        }

        return true;
    }


    private bool TestUsersMigrationOnDatabaseCopy(string backupPath)
    {
        string testCopyPath = Path.Combine(
            Application.persistentDataPath,
            MigrationTestFilePrefix + Guid.NewGuid().ToString("N") + ".db");
        SQLiteConnection testConnection = null;

        try
        {
            File.Copy(backupPath, testCopyPath, false);
            testConnection = new SQLiteConnection(testCopyPath);
            testConnection.Execute("PRAGMA foreign_keys = ON;");

            List<TableColumn> originalColumns = GetUsersTableColumns(testConnection);
            if (originalColumns.Count == 0)
            {
                Debug.LogError("The backup copy does not contain a users table.");
                return false;
            }

            List<UserMigrationSnapshot> sourceProfiles = ReadUserMigrationSnapshots(testConnection, originalColumns);
            if (!AssignAndValidateMigrationSlots(sourceProfiles))
            {
                return false;
            }

            Dictionary<string, long> originalRowCounts = GetDatabaseTableRowCounts(testConnection);
            long originalUserIdSequence = GetUserIdSequence(testConnection);
            long expectedUserIdSequence = Math.Max(originalUserIdSequence, GetMaximumProfileId(sourceProfiles));
            List<string> originalForeignKeyDefinitions = GetForeignKeyDefinitions(testConnection);
            List<ForeignKeyCheckRecord> originalForeignKeyIssues = testConnection.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
            if (originalForeignKeyIssues.Count > 0)
            {
                Debug.LogError("The database backup already has " + originalForeignKeyIssues.Count + " foreign-key violation(s); migration preflight stopped.");
                return false;
            }

            if (!WriteMigrationStateSnapshotForCopy(testConnection, sourceProfiles, originalColumns))
            {
                return false;
            }

            RebuildUsersTable(testConnection, sourceProfiles);
            if (!ValidateMigratedUsersTable(testConnection, sourceProfiles))
            {
                return false;
            }

            if (GetUserIdSequence(testConnection) != expectedUserIdSequence)
            {
                Debug.LogError("The disposable-copy migration did not preserve the SQLite AUTOINCREMENT sequence.");
                return false;
            }

            if (!AreForeignKeyDefinitionsIntact(testConnection, originalForeignKeyDefinitions) ||
                !VerifyMigrationStateSnapshotOnCopy(testConnection, sourceProfiles, originalColumns))
            {
                return false;
            }

            testConnection.Execute("DROP TABLE migration_state_verification_bezi;");
            Dictionary<string, long> migratedRowCounts = GetDatabaseTableRowCounts(testConnection);
            if (!AreTableRowCountsEqual(originalRowCounts, migratedRowCounts))
            {
                Debug.LogError("The disposable-copy migration changed one or more table row counts.");
                return false;
            }

            if (!ValidateProfileSlotOperationsOnCopy(testConnection, sourceProfiles))
            {
                return false;
            }

            Debug.Log(
                "Disposable-copy migration preflight passed for " + sourceProfiles.Count +
                " profile(s), including active-only profile lookup, soft-deactivation, nickname/slot reuse, retained child data, row counts, and foreign keys."
            );
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Disposable-copy users migration preflight failed:\n" + ex);
            return false;
        }
        finally
        {
            if (testConnection != null)
            {
                testConnection.Close();
            }

            DeleteDatabaseFileAndSidecars(testCopyPath);
        }
    }

    private static bool WriteMigrationStateSnapshotForCopy(
        SQLiteConnection connection,
        List<UserMigrationSnapshot> profiles,
        List<TableColumn> sourceColumns)
    {
        connection.Execute(@"
            CREATE TABLE migration_state_verification_bezi
            (
                user_id INTEGER NOT NULL,
                state_name TEXT NOT NULL,
                state_value INTEGER NOT NULL,
                PRIMARY KEY (user_id, state_name)
            );
        ");

        foreach (UserMigrationSnapshot profile in profiles)
        {
            foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
            {
                if (!HasColumn(sourceColumns, definition.LegacyColumnName))
                {
                    continue;
                }

                connection.Execute(@"
                    INSERT INTO migration_state_verification_bezi (user_id, state_name, state_value)
                    VALUES (?, ?, ?);
                ", profile.user_id, definition.StateName,
                    NormalizeBooleanPreference(GetSnapshotStateValue(profile, definition)));
            }
        }

        return VerifyMigrationStateSnapshotOnCopy(connection, profiles, sourceColumns);
    }

    private static bool VerifyMigrationStateSnapshotOnCopy(
        SQLiteConnection connection,
        List<UserMigrationSnapshot> profiles,
        List<TableColumn> sourceColumns)
    {
        foreach (UserMigrationSnapshot profile in profiles)
        {
            foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
            {
                if (!HasColumn(sourceColumns, definition.LegacyColumnName))
                {
                    continue;
                }

                int savedValue = connection.ExecuteScalar<int>(@"
                    SELECT state_value
                    FROM migration_state_verification_bezi
                    WHERE user_id = ? AND state_name = ?
                    LIMIT 1;
                ", profile.user_id, definition.StateName);
                int expectedValue = NormalizeBooleanPreference(GetSnapshotStateValue(profile, definition));
                if (savedValue != expectedValue)
                {
                    Debug.LogError(
                        "Disposable-copy state transfer verification failed for profile " + profile.user_id +
                        ", state key " + definition.StateName + "."
                    );
                    return false;
                }
            }
        }

        return true;
    }

    private static List<string> GetForeignKeyDefinitions(SQLiteConnection connection)
    {
        List<string> definitions = new List<string>();
        List<SqliteTableName> tables = connection.Query<SqliteTableName>(@"
            SELECT name
            FROM sqlite_master
            WHERE type = 'table' AND name NOT LIKE 'sqlite_%';
        ");

        foreach (SqliteTableName table in tables)
        {
            string escapedTableName = table.name.Replace("\"", "\"\"");
            List<ForeignKeyDefinition> foreignKeys = connection.Query<ForeignKeyDefinition>(
                "PRAGMA foreign_key_list(\"" + escapedTableName + "\");");
            foreach (ForeignKeyDefinition foreignKey in foreignKeys)
            {
                definitions.Add(
                    table.name + "|" + foreignKey.id + "|" + foreignKey.seq + "|" + foreignKey.table + "|" +
                    foreignKey.from + "|" + foreignKey.to + "|" + foreignKey.on_update + "|" +
                    foreignKey.on_delete + "|" + foreignKey.match);
            }
        }

        definitions.Sort(StringComparer.Ordinal);
        return definitions;
    }

    private static bool AreForeignKeyDefinitionsIntact(
        SQLiteConnection connection,
        List<string> expectedDefinitions)
    {
        List<string> actualDefinitions = GetForeignKeyDefinitions(connection);
        if (actualDefinitions.Count != expectedDefinitions.Count)
        {
            Debug.LogError("The users migration changed the number of foreign-key relationships.");
            return false;
        }

        for (int index = 0; index < expectedDefinitions.Count; index++)
        {
            if (actualDefinitions[index] != expectedDefinitions[index])
            {
                Debug.LogError("The users migration changed a foreign-key relationship: " + expectedDefinitions[index]);
                return false;
            }
        }

        return true;
    }

    private static Dictionary<string, long> GetDatabaseTableRowCounts(SQLiteConnection connection)


    {
        Dictionary<string, long> rowCounts = new Dictionary<string, long>();
        List<SqliteTableName> tables = connection.Query<SqliteTableName>(@"
            SELECT name
            FROM sqlite_master
            WHERE type = 'table' AND name NOT LIKE 'sqlite_%';
        ");

        foreach (SqliteTableName table in tables)
        {
            string escapedTableName = table.name.Replace("\"", "\"\"");
            long rowCount = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM \"" + escapedTableName + "\";");
            rowCounts.Add(table.name, rowCount);
        }

        return rowCounts;
    }

    private static bool AreTableRowCountsEqual(
        Dictionary<string, long> firstCounts,
        Dictionary<string, long> secondCounts)
    {
        if (firstCounts.Count != secondCounts.Count)
        {
            return false;
        }

        foreach (KeyValuePair<string, long> firstCount in firstCounts)
        {
            long secondCount;
            if (!secondCounts.TryGetValue(firstCount.Key, out secondCount) || secondCount != firstCount.Value)
            {
                return false;
            }
        }

        return true;
    }

    private static bool ValidateProfileSessionSelectionOnCopy(
        SQLiteConnection connection,
        UserMigrationSnapshot profile)
    {
        int progressRows = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM progress WHERE user_id = ?;",
            profile.user_id);
        if (progressRows != 1)
        {
            Debug.LogError("Profile " + profile.user_id + " has no unique progress row for selection test.");
            return false;
        }

        return true;
    }

    private static bool ValidateProfileSlotOperationsOnCopy(
        SQLiteConnection connection,
        List<UserMigrationSnapshot> expectedProfiles)
    {
        HashSet<int> deactivatedProfileIds = new HashSet<int>();
        foreach (UserMigrationSnapshot expectedProfile in expectedProfiles)
        {
            if (!expectedProfile.slot_value.HasValue)
            {
                return false;
            }

            if (expectedProfile.status_value != 1)
            {
                if (connection.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM users WHERE user_id = ? AND status = 1;",
                        expectedProfile.user_id) != 0)
                {
                    Debug.LogError("Inactive profile " + expectedProfile.user_id + " was selectable in the disposable migration copy.");
                    return false;
                }
                continue;
            }

            List<DatabaseUser> selectedProfiles = connection.Query<DatabaseUser>(@"
                SELECT user_id, nickname, created_at, slot_no, status
                FROM users
                WHERE slot_no = ? AND status = 1
                LIMIT 1;
            ", expectedProfile.slot_value.Value);
            if (selectedProfiles.Count != 1 || selectedProfiles[0].user_id != expectedProfile.user_id ||
                selectedProfiles[0].nickname != expectedProfile.nickname ||
                selectedProfiles[0].created_at != expectedProfile.created_at || selectedProfiles[0].status != 1)
            {
                Debug.LogError("Active slot lookup failed for migrated profile " + expectedProfile.user_id + ".");
                return false;
            }

            if (!ValidateProfileSessionSelectionOnCopy(connection, expectedProfile))
            {
                return false;
            }

            List<TableColumn> progressColumns = connection.Query<TableColumn>("PRAGMA table_info(progress);");
            string checkpointExpression = HasColumn(progressColumns, "checkpoint")
                ? "p.checkpoint AS checkpoint"
                : (HasColumn(progressColumns, "current_checkpoint")
                    ? "p.current_checkpoint AS checkpoint"
                    : "'" + InitialProfileCheckpointId + "' AS checkpoint");
            string playTimeExpression = HasColumn(progressColumns, "play_time")
                ? "COALESCE(p.play_time, 0) AS play_time"
                : (HasColumn(progressColumns, "total_play_time_seconds")
                    ? "COALESCE(p.total_play_time_seconds, 0) AS play_time"
                    : "0 AS play_time");
            List<DatabaseProfileSummary> loadedProfiles = connection.Query<DatabaseProfileSummary>(@"
                SELECT u.user_id AS user_id,
                    u.nickname AS nickname,
                    p.last_played AS last_played,
                    " + checkpointExpression + @",
                    COALESCE(p.progress_percent, 0) AS progress_percent,
                    " + playTimeExpression + @"
                FROM users u
                LEFT JOIN progress p ON p.user_id = u.user_id
                WHERE u.slot_no = ? AND u.status = 1
                LIMIT 1;
            ", expectedProfile.slot_value.Value);
            if (loadedProfiles.Count != 1 || loadedProfiles[0].user_id != expectedProfile.user_id)
            {
                Debug.LogError("Active profile summary load failed for migrated profile " + expectedProfile.user_id + ".");
                return false;
            }

            Dictionary<string, long> childRowCounts = GetUserDependentRowCounts(connection, expectedProfile.user_id);
            int updatedRows = connection.Execute(
                "UPDATE users SET status = 0 WHERE user_id = ? AND slot_no = ? AND status = 1;",
                expectedProfile.user_id,
                expectedProfile.slot_value.Value);
            if (updatedRows != 1 || connection.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM users WHERE user_id = ? AND status = 0;",
                    expectedProfile.user_id) != 1)
            {
                Debug.LogError("Profile deactivation failed for user " + expectedProfile.user_id + " in the disposable test database.");
                return false;
            }
            deactivatedProfileIds.Add(expectedProfile.user_id);
            if (connection.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM users WHERE user_id = ? AND status = 1;",
                    expectedProfile.user_id) != 0 ||
                !AreTableRowCountsEqual(childRowCounts, GetUserDependentRowCounts(connection, expectedProfile.user_id)))
            {
                Debug.LogError("Deactivated profile " + expectedProfile.user_id + " remained selectable or lost dependent data.");
                return false;
            }

            connection.Execute(@"
                INSERT INTO users (nickname, created_at, slot_no, status)
                VALUES (?, ?, ?, 1);
            ", expectedProfile.nickname, expectedProfile.created_at, expectedProfile.slot_value.Value);
            int replacementUserId = (int)connection.ExecuteScalar<long>("SELECT last_insert_rowid();");
            if (replacementUserId <= 0 || connection.ExecuteScalar<int>(@"
                    SELECT COUNT(*) FROM users
                    WHERE user_id = ? AND nickname = ? COLLATE BINARY AND slot_no = ? AND status = 1;
                ", replacementUserId, expectedProfile.nickname, expectedProfile.slot_value.Value) != 1 ||
                connection.ExecuteScalar<int>(@"
                    SELECT COUNT(*) FROM users
                    WHERE nickname = ? COLLATE BINARY AND status = 1;
                ", expectedProfile.nickname) != 1 ||
                connection.ExecuteScalar<int>(@"
                    SELECT COUNT(*) FROM users
                    WHERE slot_no = ? AND status = 1;
                ", expectedProfile.slot_value.Value) != 1)
            {
                Debug.LogError("The disposable migration copy could not reuse the deactivated profile's nickname and slot.");
                return false;
            }

            foreach (UserMigrationSnapshot remainingProfile in expectedProfiles)
            {
                if (remainingProfile.user_id == expectedProfile.user_id || remainingProfile.status_value != 1 ||
                    deactivatedProfileIds.Contains(remainingProfile.user_id))
                {
                    continue;
                }

                if (connection.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM users WHERE user_id = ? AND slot_no = ? AND status = 1;",
                        remainingProfile.user_id,
                        remainingProfile.slot_value.Value) != 1)
                {
                    Debug.LogError("Deactivating profile " + expectedProfile.user_id + " affected active profile " + remainingProfile.user_id + ".");
                    return false;
                }
            }

            List<ForeignKeyCheckRecord> violations = connection.Query<ForeignKeyCheckRecord>("PRAGMA foreign_key_check;");
            if (violations.Count > 0)
            {
                Debug.LogError("Soft-deactivating profile " + expectedProfile.user_id + " left " + violations.Count + " foreign-key violation(s).");
                return false;
            }
        }

        return true;
    }

    private static Dictionary<string, long> GetUserDependentRowCounts(SQLiteConnection connection, int userId)
    {
        Dictionary<string, long> rowCounts = new Dictionary<string, long>(StringComparer.Ordinal);
        List<SqliteTableName> tables = connection.Query<SqliteTableName>(@"
            SELECT name FROM sqlite_master
            WHERE type = 'table' AND name NOT LIKE 'sqlite_%'
            ORDER BY name ASC;
        ");
        foreach (SqliteTableName table in tables)
        {
            if (table.name == "users")
            {
                continue;
            }

            string quotedTableName = "\"" + table.name.Replace("\"", "\"\"") + "\"";
            List<TableColumn> columns = connection.Query<TableColumn>("PRAGMA table_info(" + quotedTableName + ");");
            if (!HasColumn(columns, "user_id"))
            {
                continue;
            }

            rowCounts.Add(
                table.name,
                connection.ExecuteScalar<long>("SELECT COUNT(*) FROM " + quotedTableName + " WHERE user_id = ?;", userId));
        }
        return rowCounts;
    }

    private static void DeleteDatabaseFileAndSidecars(string path)
    {
        string[] paths = { path, path + "-wal", path + "-shm" };
        foreach (string candidatePath in paths)
        {
            if (File.Exists(candidatePath))
            {
                File.Delete(candidatePath);
            }
        }
    }


    private void EnsureExistingProfileCheckpoints()
    {
        string now = DateTime.UtcNow.ToString("o");
        int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
        string emailCheckpointId = schemaVersion >= CurrentSchemaVersion
            ? ScenarioCompletionScenarioId
            : SchemaV3ScenarioCompletionScenarioId;
        List<ProfileUserId> profiles = db.Query<ProfileUserId>("SELECT user_id FROM users ORDER BY user_id ASC;");
        db.RunInTransaction(() =>
        {
            foreach (ProfileUserId profile in profiles)
            {
                int tutorialCompleted = PlayerPrefs.GetInt(CreateGameStatePreferenceKey(TutorialCompletedStateName, profile.user_id), 0) == 1 ? 1 : 0;
                db.Execute(@"
                    UPDATE progress
                    SET checkpoint = CASE
                            WHEN EXISTS (SELECT 1 FROM scenario_completions sc WHERE sc.user_id = progress.user_id AND sc.scenario_id = 1) THEN ?
                            WHEN EXISTS (SELECT 1 FROM assessments a WHERE a.user_id = progress.user_id AND a.assessment_type = 'PRE_TEST') THEN 'quickcheck-pretest'
                            WHEN ? = 1 THEN 'desktop-tutorial'
                            ELSE ?
                        END,
                        progress_percent = MAX(progress_percent, CASE
                            WHEN EXISTS (SELECT 1 FROM scenario_completions sc WHERE sc.user_id = progress.user_id AND sc.scenario_id = 1) THEN 25
                            WHEN EXISTS (SELECT 1 FROM assessments a WHERE a.user_id = progress.user_id AND a.assessment_type = 'PRE_TEST') THEN 10
                            WHEN ? = 1 THEN 5
                            ELSE progress_percent
                        END),
                        last_played = COALESCE(last_played, ?)
                    WHERE user_id = ? AND (checkpoint IS NULL OR TRIM(checkpoint) = '' OR checkpoint = ?);
                ", emailCheckpointId, tutorialCompleted, InitialProfileCheckpointId, tutorialCompleted, now, profile.user_id, LegacyInitialProfileCheckpointId);
            }
        });
    }

    private void CreateUsersTable()
    {
        db.Execute(@"
            CREATE TABLE IF NOT EXISTS users
            (
                user_id INTEGER PRIMARY KEY AUTOINCREMENT,
                nickname TEXT NOT NULL,
                created_at TEXT NOT NULL,
                slot_no INTEGER NOT NULL CHECK (slot_no BETWEEN 1 AND 3),
                status INTEGER NOT NULL DEFAULT 1
            );
        ");
        CreateUsersIndexes(db);
    }

    private static void CreateUsersIndexes(SQLiteConnection connection)
    {
        connection.Execute(@"
            CREATE UNIQUE INDEX IF NOT EXISTS idx_users_active_slot_no_unique
            ON users(slot_no) WHERE status = 1;
        ");
        connection.Execute(@"
            CREATE UNIQUE INDEX IF NOT EXISTS idx_users_active_nickname_unique
            ON users(nickname) WHERE status = 1;
        ");
    }

    private void CreateObjectiveNotificationStateTable()
    {
        db.Execute(@"
            CREATE TABLE IF NOT EXISTS objective_notification_state
            (
                user_id INTEGER NOT NULL,
                objective_id TEXT NOT NULL,
                seen INTEGER NOT NULL DEFAULT 0,
                sound_played INTEGER NOT NULL DEFAULT 0,
                announced INTEGER NOT NULL DEFAULT 0,

                PRIMARY KEY (user_id, objective_id),

                FOREIGN KEY (user_id)
                    REFERENCES users(user_id)
                    ON DELETE CASCADE
            );
        ");
    }

    private void EnsureObjectiveNotificationAnnouncedColumn()
    {
        List<TableColumn> columns = db.Query<TableColumn>(
            "PRAGMA table_info(objective_notification_state);"
        );

        bool hasAnnouncedColumn = false;
        foreach (TableColumn column in columns)
        {
            if (column.name == "announced")
            {
                hasAnnouncedColumn = true;
                break;
            }
        }

        db.RunInTransaction(() =>
        {
            if (!hasAnnouncedColumn)
            {
                db.Execute(@"
                    ALTER TABLE objective_notification_state
                    ADD COLUMN announced INTEGER NOT NULL DEFAULT 0;
                ");
            }

            db.Execute(@"
                UPDATE objective_notification_state
                SET announced = 1
                WHERE announced = 0 AND (seen = 1 OR sound_played = 1);
            ");
        });
    }

    private bool TryMigrateObjectiveNotificationStateToPlayerPrefsV2()
    {
        try
        {
            int schemaVersion = db.ExecuteScalar<int>("PRAGMA user_version;");
            if (schemaVersion >= SchemaV2)
            {
                useObjectiveNotificationPlayerPrefs = !DoesTableExist(db, "objective_notification_state");
                return useObjectiveNotificationPlayerPrefs;
            }
            if (!DoesTableExist(db, "objective_notification_state"))
            {
                throw new InvalidOperationException("The legacy objective notification table is missing; migration cannot be verified.");
            }

            string backupPath = CreatePreMigrationDatabaseBackup(ObjectiveNotificationMigrationBackupSuffix);
            if (string.IsNullOrEmpty(backupPath))
            {
                throw new InvalidOperationException("Could not create the dedicated objective-state migration backup.");
            }

            List<ObjectiveNotificationProfileRecord> profiles = db.Query<ObjectiveNotificationProfileRecord>(
                "SELECT user_id FROM users;");
            Dictionary<int, HashSet<string>> expectedIdsByUser = new Dictionary<int, HashSet<string>>();
            foreach (ObjectiveNotificationProfileRecord profile in profiles)
            {
                if (profile.user_id <= 0 || expectedIdsByUser.ContainsKey(profile.user_id))
                {
                    throw new InvalidOperationException("The profile table contains an invalid or duplicate user ID.");
                }
                expectedIdsByUser.Add(profile.user_id, new HashSet<string>(StringComparer.Ordinal));
            }

            List<ObjectiveNotificationStateMigrationRecord> legacyRows = db.Query<ObjectiveNotificationStateMigrationRecord>(@"
                SELECT user_id, objective_id, seen, sound_played, announced
                FROM objective_notification_state
                ORDER BY user_id, objective_id;
            ");
            foreach (ObjectiveNotificationStateMigrationRecord row in legacyRows)
            {
                if (row.user_id <= 0 || string.IsNullOrWhiteSpace(row.objective_id) ||
                    (row.seen != 0 && row.seen != 1) ||
                    (row.sound_played != 0 && row.sound_played != 1) ||
                    (row.announced != 0 && row.announced != 1) ||
                    !expectedIdsByUser.ContainsKey(row.user_id))
                {
                    throw new InvalidOperationException("Legacy objective notification state contains an invalid profile, objective ID, or flag value.");
                }
                expectedIdsByUser[row.user_id].Add(EncodeObjectiveId(row.objective_id));
            }

            foreach (KeyValuePair<int, HashSet<string>> profileIds in expectedIdsByUser)
            {
                List<string> encodedIds = new List<string>(profileIds.Value);
                encodedIds.Sort(StringComparer.Ordinal);
                PlayerPrefs.SetString(CreateObjectiveNotificationIndexPreferenceKey(profileIds.Key), string.Join(",", encodedIds.ToArray()));
            }

            foreach (ObjectiveNotificationStateMigrationRecord row in legacyRows)
            {
                string encodedObjectiveId = EncodeObjectiveId(row.objective_id);
                PlayerPrefs.SetInt(CreateObjectiveNotificationPreferenceKey(row.user_id, encodedObjectiveId, "seen"), row.seen);
                PlayerPrefs.SetInt(CreateObjectiveNotificationPreferenceKey(row.user_id, encodedObjectiveId, "sound_played"), row.sound_played);
                PlayerPrefs.SetInt(CreateObjectiveNotificationPreferenceKey(row.user_id, encodedObjectiveId, "announced"), row.announced);
            }

            PlayerPrefs.Save();

            foreach (ObjectiveNotificationStateMigrationRecord row in legacyRows)
            {
                string encodedObjectiveId = EncodeObjectiveId(row.objective_id);
                if (PlayerPrefs.GetInt(CreateObjectiveNotificationPreferenceKey(row.user_id, encodedObjectiveId, "seen"), -1) != row.seen ||
                    PlayerPrefs.GetInt(CreateObjectiveNotificationPreferenceKey(row.user_id, encodedObjectiveId, "sound_played"), -1) != row.sound_played ||
                    PlayerPrefs.GetInt(CreateObjectiveNotificationPreferenceKey(row.user_id, encodedObjectiveId, "announced"), -1) != row.announced)
                {
                    throw new InvalidOperationException("A migrated objective notification flag did not read back with its original value.");
                }
            }
            foreach (KeyValuePair<int, HashSet<string>> profileIds in expectedIdsByUser)
            {
                if (!ObjectiveNotificationIndexMatches(profileIds.Key, profileIds.Value))
                {
                    throw new InvalidOperationException("A migrated objective notification ID registry did not verify.");
                }
            }

            db.RunInTransaction(() =>
            {
                if (db.ExecuteScalar<int>("PRAGMA user_version;") >= SchemaV2 ||
                    !DoesTableExist(db, "objective_notification_state"))
                {
                    throw new InvalidOperationException("The objective notification migration source changed before commit.");
                }
                db.Execute("DROP TABLE objective_notification_state;");
                db.Execute("PRAGMA user_version = " + SchemaV2 + ";");
            });

            useObjectiveNotificationPlayerPrefs = true;
            Debug.Log("Objective notification state migration v2 completed and verified. Backup retained at " + backupPath);
            return true;
        }
        catch (Exception ex)
        {
            useObjectiveNotificationPlayerPrefs = false;
            Debug.LogError("Objective notification state migration v2 did not complete; the legacy table remains authoritative and SQL fallback is active:\n" + ex);
            return false;
        }
    }

    private static string EncodeObjectiveId(string objectiveId)
    {
        return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(objectiveId))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string CreateObjectiveNotificationPreferenceKey(int userId, string encodedObjectiveId, string stateName)
    {
        return ObjectiveNotificationPreferencePrefix + userId + "." + encodedObjectiveId + "." + stateName;
    }

    private static string CreateObjectiveNotificationIndexPreferenceKey(int userId)
    {
        return ObjectiveNotificationIndexPreferencePrefix + userId;
    }

    private static string RegisterObjectiveNotificationId(int userId, string objectiveId, bool saveImmediately)
    {
        string encodedObjectiveId = EncodeObjectiveId(objectiveId);
        string indexKey = CreateObjectiveNotificationIndexPreferenceKey(userId);
        HashSet<string> registeredIds = ReadObjectiveNotificationIndex(userId);
        if (registeredIds.Add(encodedObjectiveId))
        {
            List<string> orderedIds = new List<string>(registeredIds);
            orderedIds.Sort(StringComparer.Ordinal);
            PlayerPrefs.SetString(indexKey, string.Join(",", orderedIds.ToArray()));
            if (saveImmediately)
            {
                PlayerPrefs.Save();
            }
        }
        return encodedObjectiveId;
    }

    private static HashSet<string> ReadObjectiveNotificationIndex(int userId)
    {
        HashSet<string> registeredIds = new HashSet<string>(StringComparer.Ordinal);
        string index = PlayerPrefs.GetString(CreateObjectiveNotificationIndexPreferenceKey(userId), string.Empty);
        if (string.IsNullOrEmpty(index))
        {
            return registeredIds;
        }
        string[] encodedIds = index.Split(',');
        foreach (string encodedId in encodedIds)
        {
            if (!string.IsNullOrEmpty(encodedId))
            {
                registeredIds.Add(encodedId);
            }
        }
        return registeredIds;
    }

    private static bool ObjectiveNotificationIndexMatches(int userId, HashSet<string> expectedIds)
    {
        if (!PlayerPrefs.HasKey(CreateObjectiveNotificationIndexPreferenceKey(userId)))
        {
            return false;
        }
        HashSet<string> actualIds = ReadObjectiveNotificationIndex(userId);
        if (actualIds.Count != expectedIds.Count)
        {
            return false;
        }
        foreach (string expectedId in expectedIds)
        {
            if (!actualIds.Contains(expectedId))
            {
                return false;
            }
        }
        return true;
    }

    private static string CanonicalizeObjectiveId(string objectiveId)
    {
        if (string.Equals(objectiveId, LegacyChecklistTaskObjectiveId, StringComparison.Ordinal) ||
            string.Equals(objectiveId, PreviousChecklistTaskObjectiveId, StringComparison.Ordinal)) return ChecklistTaskObjectiveId;
        if (string.Equals(objectiveId, LegacyScenarioTaskObjectiveId, StringComparison.Ordinal) ||
            string.Equals(objectiveId, PreviousScenarioTaskObjectiveId, StringComparison.Ordinal)) return ScenarioTaskObjectiveId;
        if (string.Equals(objectiveId, LegacyScenarioCompletionObjectiveId, StringComparison.Ordinal)) return ScenarioCompletionObjectiveId;
        return objectiveId;
    }

    private static string[] GetLegacyObjectiveIdAliases(string canonicalObjectiveId)
    {
        if (string.Equals(canonicalObjectiveId, ChecklistTaskObjectiveId, StringComparison.Ordinal))
        {
            return new[] { PreviousChecklistTaskObjectiveId, LegacyChecklistTaskObjectiveId };
        }
        if (string.Equals(canonicalObjectiveId, ScenarioTaskObjectiveId, StringComparison.Ordinal))
        {
            return new[] { PreviousScenarioTaskObjectiveId, LegacyScenarioTaskObjectiveId };
        }
        if (string.Equals(canonicalObjectiveId, ScenarioCompletionObjectiveId, StringComparison.Ordinal))
        {
            return new[] { LegacyScenarioCompletionObjectiveId };
        }
        return Array.Empty<string>();
    }

    private int GetObjectiveNotificationDatabaseFlag(int userId, string objectiveId, string stateName)
    {
        string columnName;
        switch (stateName)
        {
            case "seen": columnName = "seen"; break;
            case "announced": columnName = "announced"; break;
            case "sound_played": columnName = "sound_played"; break;
            default: throw new ArgumentOutOfRangeException("stateName");
        }

        string canonicalObjectiveId = CanonicalizeObjectiveId(objectiveId);
        List<string> objectiveIds = new List<string> { canonicalObjectiveId };
        objectiveIds.AddRange(GetLegacyObjectiveIdAliases(canonicalObjectiveId));
        string[] placeholders = new string[objectiveIds.Count];
        object[] queryArguments = new object[objectiveIds.Count + 1];
        queryArguments[0] = userId;
        for (int index = 0; index < objectiveIds.Count; index++)
        {
            placeholders[index] = "?";
            queryArguments[index + 1] = objectiveIds[index];
        }
        string query = "SELECT COUNT(*) FROM objective_notification_state " +
                       "WHERE user_id = ? AND objective_id IN (" + string.Join(", ", placeholders) + ") AND " + columnName + " = 1;";
        return db.ExecuteScalar<int>(query, queryArguments);
    }

    private bool SetObjectiveNotificationDatabaseFlag(int userId, string objectiveId, string stateName, int value)
    {
        string columnName;
        switch (stateName)
        {
            case "seen": columnName = "seen"; break;
            case "announced": columnName = "announced"; break;
            case "sound_played": columnName = "sound_played"; break;
            default: throw new ArgumentOutOfRangeException("stateName");
        }

        string canonicalObjectiveId = CanonicalizeObjectiveId(objectiveId);
        List<string> objectiveIds = new List<string> { canonicalObjectiveId };
        if (!isEmailRenameMigrationComplete)
        {
            objectiveIds.AddRange(GetLegacyObjectiveIdAliases(canonicalObjectiveId));
        }
        db.RunInTransaction(() =>
        {
            foreach (string id in objectiveIds)
            {
                db.Execute(@"
                    INSERT OR IGNORE INTO objective_notification_state
                        (user_id, objective_id, seen, sound_played, announced)
                    VALUES (?, ?, 0, 0, 0);
                ", userId, id);
                int updatedRows = db.Execute(
                    "UPDATE objective_notification_state SET " + columnName + " = ? WHERE user_id = ? AND objective_id = ?;",
                    value, userId, id);
                if (updatedRows != 1)
                {
                    throw new InvalidOperationException("Objective notification state was not updated for " + id + ".");
                }
            }
        });
        return true;
    }

    private int GetObjectiveNotificationPreferenceValue(int userId, string objectiveId, string stateName)
    {
        string canonicalObjectiveId = CanonicalizeObjectiveId(objectiveId);
        string encodedObjectiveId = RegisterObjectiveNotificationId(userId, canonicalObjectiveId, true);
        int value = PlayerPrefs.GetInt(CreateObjectiveNotificationPreferenceKey(userId, encodedObjectiveId, stateName), 0);
        foreach (string legacyAlias in GetLegacyObjectiveIdAliases(canonicalObjectiveId))
        {
            string legacyEncodedId = EncodeObjectiveId(legacyAlias);
            if (PlayerPrefs.GetInt(CreateObjectiveNotificationPreferenceKey(userId, legacyEncodedId, stateName), 0) == 1)
            {
                value = 1;
            }
        }
        return value;
    }

    private bool SetObjectiveNotificationPreferenceValue(int userId, string objectiveId, string stateName, int value, bool saveImmediately)
    {
        string canonicalObjectiveId = CanonicalizeObjectiveId(objectiveId);
        string encodedObjectiveId = RegisterObjectiveNotificationId(userId, canonicalObjectiveId, false);
        string preferenceKey = CreateObjectiveNotificationPreferenceKey(userId, encodedObjectiveId, stateName);
        PlayerPrefs.SetInt(preferenceKey, value);
        List<string> legacyPreferenceKeys = new List<string>();
        if (!isEmailRenameMigrationComplete)
        {
            foreach (string legacyAlias in GetLegacyObjectiveIdAliases(canonicalObjectiveId))
            {
                string legacyEncodedId = RegisterObjectiveNotificationId(userId, legacyAlias, false);
                string legacyPreferenceKey = CreateObjectiveNotificationPreferenceKey(userId, legacyEncodedId, stateName);
                PlayerPrefs.SetInt(legacyPreferenceKey, value);
                legacyPreferenceKeys.Add(legacyPreferenceKey);
            }
        }
        if (saveImmediately) PlayerPrefs.Save();
        if (PlayerPrefs.GetInt(preferenceKey, -1) != value)
        {
            return false;
        }
        foreach (string legacyPreferenceKey in legacyPreferenceKeys)
        {
            if (PlayerPrefs.GetInt(legacyPreferenceKey, -1) != value)
            {
                return false;
            }
        }
        return true;
    }

    private static string CanonicalizeScenarioEmailReadId(string scenarioId)
    {
        string normalizedScenarioId = scenarioId == null ? string.Empty : scenarioId.Trim();
        int mappedScenarioId;
        return TryMapScenarioId(normalizedScenarioId, out mappedScenarioId) && mappedScenarioId == 1
            ? ScenarioCompletionScenarioId
            : normalizedScenarioId;
    }

    private int GetScenarioEmailReadPreferenceValue(int userId, string scenarioId)
    {
        string canonicalScenarioId = CanonicalizeScenarioEmailReadId(scenarioId);
        string canonicalKey = CreateScenarioEmailReadPreferenceKey(userId, canonicalScenarioId);
        bool hasCanonicalValue = PlayerPrefs.HasKey(canonicalKey);
        int read = PlayerPrefs.GetInt(canonicalKey, 0);
        if ((!isCanonicalEmailScenarioMigrationComplete || !hasCanonicalValue) &&
            string.Equals(canonicalScenarioId, ScenarioCompletionScenarioId, StringComparison.Ordinal))
        {
            string[] aliases = { SchemaV3ScenarioCompletionScenarioId, LegacyScenarioCompletionScenarioId, "1" };
            foreach (string alias in aliases)
            {
                if (PlayerPrefs.GetInt(CreateScenarioEmailReadPreferenceKey(userId, alias), 0) == 1)
                {
                    read = 1;
                    break;
                }
            }
        }
        return read;
    }

    private bool SetScenarioEmailReadPreferenceValue(int userId, string scenarioId, int value)
    {
        string canonicalScenarioId = CanonicalizeScenarioEmailReadId(scenarioId);
        string preferenceKey = CreateScenarioEmailReadPreferenceKey(userId, canonicalScenarioId);
        PlayerPrefs.SetInt(preferenceKey, value);
        List<string> legacyPreferenceKeys = new List<string>();
        if (!isCanonicalEmailScenarioMigrationComplete && string.Equals(canonicalScenarioId, ScenarioCompletionScenarioId, StringComparison.Ordinal))
        {
            string[] aliases = { SchemaV3ScenarioCompletionScenarioId, LegacyScenarioCompletionScenarioId, "1" };
            foreach (string alias in aliases)
            {
                string legacyPreferenceKey = CreateScenarioEmailReadPreferenceKey(userId, alias);
                PlayerPrefs.SetInt(legacyPreferenceKey, value);
                legacyPreferenceKeys.Add(legacyPreferenceKey);
            }
        }
        PlayerPrefs.Save();
        if (PlayerPrefs.GetInt(preferenceKey, -1) != value)
        {
            return false;
        }
        foreach (string legacyPreferenceKey in legacyPreferenceKeys)
        {
            if (PlayerPrefs.GetInt(legacyPreferenceKey, -1) != value)
            {
                return false;
            }
        }
        return true;
    }

    private bool DoesProfileExist(int userId)
    {
        return db != null && userId > 0 &&
               db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ? AND status = 1;", userId) == 1;
    }

    private void CreateScenariosTable()
    {
        SeedAndValidateScenarioCatalog();
    }

    private void CreateProgressTable()
    {
        db.Execute(@"
            CREATE TABLE IF NOT EXISTS progress
            (
                progress_id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL UNIQUE,
                checkpoint TEXT NULL,
                score INTEGER NOT NULL DEFAULT 0,
                last_played TEXT NULL,
                progress_percent REAL NOT NULL DEFAULT 0,
                play_time REAL NOT NULL DEFAULT 0,
                FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE
            );
        ");
    }

    private void CreateScenarioActionsTable()
    {
        db.Execute(@"
            CREATE TABLE IF NOT EXISTS scenario_actions
            (
                action_id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL,
                scenario_id INTEGER NOT NULL,
                player_action TEXT NOT NULL,
                is_correct INTEGER NOT NULL CHECK (is_correct IN (0, 1)),
                response_time REAL NOT NULL CHECK (response_time >= 0),
                UNIQUE (user_id, scenario_id),
                FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE,
                FOREIGN KEY (scenario_id) REFERENCES scenarios(scenario_id) ON DELETE CASCADE
            );
        ");
    }

    private void CreateScenarioCompletionsTable()
    {
        db.Execute(@"
            CREATE TABLE IF NOT EXISTS scenario_completions
            (
                completion_id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL,
                scenario_id INTEGER NOT NULL,
                completed_at TEXT NOT NULL,
                UNIQUE (user_id, scenario_id),
                FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE,
                FOREIGN KEY (scenario_id) REFERENCES scenarios(scenario_id) ON DELETE CASCADE
            );
        ");
    }


    /// <summary>Checks whether a nickname already exists using an exact-case comparison.</summary>
    /// <param name="nickname">The nickname to look up.</param>
    /// <returns>True when the nickname is already stored; otherwise, false.</returns>
    public bool DoesNicknameExist(string nickname)
    {
        if (!IsDatabaseReady || string.IsNullOrWhiteSpace(nickname))
        {
            return false;
        }

        try
        {
            int count = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM users WHERE nickname = ? COLLATE BINARY AND status = 1",
                nickname.Trim()
            );

            return count > 0;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to check nickname availability: " + ex);
            return false;
        }
    }


    private bool IsSlotOccupied(int slotNo)
    {
        int count = db.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM users WHERE slot_no = ? AND status = 1",
            slotNo
        );

        return count > 0;
    }

    public bool HasAnyUsers()
    {
        if (!IsDatabaseReady)
        {
            Debug.LogWarning(
                "Database is not ready."
            );

            return false;
        }

        try
        {
            int count = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM users WHERE status = 1;"
            );

            return count > 0;
        }
        catch (Exception ex)
        {
            Debug.LogError(
                "Failed to check users:\n" + ex
            );

            return false;
        }
    }

    /// <summary>
    /// Checks whether a player profile has completed or skipped the desktop tutorial.
    /// </summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>True when the tutorial was completed; otherwise, false.</returns>
    public bool HasCompletedDesktopTutorial(int userId)
    {
        if (!IsDatabaseReady || !DoesProfileExist(userId))
        {
            return false;
        }

        return PlayerPrefs.GetInt(
            CreateGameStatePreferenceKey(TutorialCompletedStateName, userId),
            0) == 1;
    }

    /// <summary>
    /// Marks the desktop tutorial as completed for one player profile.
    /// </summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <returns>True when the profile's completion flag was saved.</returns>
    public bool MarkDesktopTutorialCompleted(int userId)
    {
        int runId = CurrentRunId;
        if (!IsDatabaseReady || userId <= 0 || !CanWriteForActiveProfile(userId, runId))
        {
            Debug.LogWarning("Cannot mark desktop tutorial complete outside the active profile run.");
            return false;
        }
        string preferenceKey = CreateGameStatePreferenceKey(TutorialCompletedStateName, userId);
        bool hadPreviousValue = PlayerPrefs.HasKey(preferenceKey);
        int previousValue = PlayerPrefs.GetInt(preferenceKey, 0);
        try
        {
            PlayerPrefs.SetInt(preferenceKey, 1);
            PlayerPrefs.Save();
            string now = DateTime.UtcNow.ToString("o");
            if (!IsCurrentProfileRun(userId, runId))
            {
                throw new InvalidOperationException("Tutorial checkpoint writes require the current profile run.");
            }
            int updatedRows = db.Execute(@"
                UPDATE progress
                SET checkpoint = 'desktop-tutorial', progress_percent = MAX(progress_percent, 5), last_played = ?
                WHERE user_id = ?;
            ", now, userId);
            if (updatedRows != 1)
            {
                throw new InvalidOperationException("Tutorial checkpoint could not be saved for the active profile.");
            }
            return true;
        }
        catch (Exception ex)
        {
            if (hadPreviousValue) PlayerPrefs.SetInt(preferenceKey, previousValue);
            else PlayerPrefs.DeleteKey(preferenceKey);
            PlayerPrefs.Save();
            Debug.LogError("Failed to save desktop tutorial completion and checkpoint:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Atomically claims the one-time save toast shown when a profile completes the pre-test.
    /// </summary>
    /// <param name="userId">The database ID of the profile to claim the toast for.</param>
    /// <returns>True only when this call changes the eligible profile's claim flag.</returns>
    public bool TryClaimPreTestCompletionSaveToast(int userId)
    {
        if (!IsDatabaseReady || !DoesProfileExist(userId))
        {
            return false;
        }

        string tutorialKey = CreateGameStatePreferenceKey(TutorialCompletedStateName, userId);
        string toastKey = CreateGameStatePreferenceKey(PreTestToastShownStateName, userId);
        if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ? AND status = 1;", userId) != 1 ||
            PlayerPrefs.GetInt(tutorialKey, 0) != 1 ||
            PlayerPrefs.GetInt(toastKey, 0) != 0)
        {
            return false;
        }

        PlayerPrefs.SetInt(toastKey, 1);
        PlayerPrefs.Save();
        return PlayerPrefs.GetInt(toastKey, 0) == 1;
    }

    /// <summary>
    /// Backward-compatible alias for claiming the profile's pre-test completion toast.
    /// </summary>
    /// <param name="userId">The database ID of the profile to claim the toast for.</param>
    /// <returns>True only when this call changes the eligible profile's claim flag.</returns>
    public bool TryClaimFirstPostTutorialSaveToast(int userId)
    {
        return TryClaimPreTestCompletionSaveToast(userId);
    }

    /// <summary>
    /// Atomically claims the one-time save toast shown when the active profile completes the Desktop tutorial.
    /// </summary>
    /// <param name="userId">The database ID of the active profile.</param>
    /// <returns>True only when this call changes the profile's tutorial toast flag.</returns>
    public bool TryClaimDesktopTutorialSaveToast(int userId)
    {
        int runId = CurrentRunId;
        if (!IsDatabaseReady || db == null || userId <= 0 || runId <= 0)
        {
            return false;
        }

        try
        {
            if (!CanWriteForActiveProfile(userId, runId))
            {
                throw new InvalidOperationException(
                    "Desktop tutorial toast claim requires the current profile run."
                );
            }

            string preferenceKey = CreateGameStatePreferenceKey(TutorialToastShownStateName, userId);
            if (PlayerPrefs.GetInt(preferenceKey, 0) != 0)
            {
                return false;
            }

            PlayerPrefs.SetInt(preferenceKey, 1);
            PlayerPrefs.Save();
            return PlayerPrefs.GetInt(preferenceKey, 0) == 1;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to claim desktop tutorial save toast:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Checks whether a player profile has completed the intro cutscene.
    /// </summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>True when the intro cutscene was completed; otherwise, false.</returns>
    public bool HasCompletedIntroCutscene(int userId)
    {
        if (!IsDatabaseReady || !DoesProfileExist(userId))
        {
            return false;
        }

        return PlayerPrefs.GetInt(
            CreateGameStatePreferenceKey(CutsceneCompletedStateName, userId),
            0) == 1;
    }

    /// <summary>
    /// Marks the intro cutscene as completed for one player profile.
    /// </summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <returns>True when the profile's completion flag was saved.</returns>
    public bool MarkIntroCutsceneCompleted(int userId)
    {
        if (!IsDatabaseReady || !DoesProfileExist(userId))
        {
            Debug.LogWarning("Cannot mark intro cutscene complete without an active profile.");
            return false;
        }

        try
        {
            string preferenceKey = CreateGameStatePreferenceKey(CutsceneCompletedStateName, userId);
            PlayerPrefs.SetInt(preferenceKey, 1);
            PlayerPrefs.Save();
            return PlayerPrefs.GetInt(preferenceKey, 0) == 1;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save intro cutscene completion:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Restores notification state for unfinished work in a fresh desktop session and restarts an uncommitted Message scenario.
    /// </summary>
    /// <param name="userId">The active profile's database ID.</param>
    /// <returns>True when unfinished objective state was checked successfully; otherwise, false.</returns>
    public bool ResetUnfinishedObjectiveNotificationsForNewDesktopSession(int userId)
    {
        if (!IsDatabaseReady || db == null || userId <= 0 || !IsCurrentProfileRun(userId, CurrentRunId))
        {
            Debug.LogWarning("Cannot restore unfinished objective notifications without the active profile run.");
            return false;
        }
        try
        {
            bool resetScenarioEmailReadState = false;
            bool resetChecklistNotificationState = false;
            bool resetScenarioNotificationState = false;
            bool resetMessageNotificationState = false;
            bool resetMessageScenarioProgress = false;
            bool resetChecklistFinalReviewNotificationState = false;
            db.RunInTransaction(() =>
            {
                int completedPreTestCount = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM assessments WHERE user_id = ? AND assessment_type = 'PRE_TEST';", userId);
                if (completedPreTestCount == 0)
                {
                    if (useObjectiveNotificationPlayerPrefs)
                    {
                        resetChecklistNotificationState = true;
                    }
                    else
                    {
                        db.Execute(@"
                            UPDATE objective_notification_state SET seen = 0, sound_played = 0
                            WHERE user_id = ? AND objective_id IN (?, ?, ?);
                        ", userId, ChecklistTaskObjectiveId, PreviousChecklistTaskObjectiveId, LegacyChecklistTaskObjectiveId);
                    }
                    return;
                }
                int completedScenarioCount = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM scenario_completions WHERE user_id = ? AND scenario_id = 1;", userId);
                if (completedScenarioCount == 0)
                {
                    if (useObjectiveNotificationPlayerPrefs)
                    {
                        resetScenarioNotificationState = true;
                    }
                    else
                    {
                        db.Execute(@"
                            UPDATE objective_notification_state
                            SET seen = 0, announced = 0, sound_played = 0
                            WHERE user_id = ? AND objective_id IN (?, ?, ?);
                        ", userId, ScenarioTaskObjectiveId, PreviousScenarioTaskObjectiveId, LegacyScenarioTaskObjectiveId);
                    }
                    resetScenarioEmailReadState = true;
                }
                else
                {
                    int completedMessageScenarioCount = db.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM scenario_completions WHERE user_id = ? AND scenario_id = 2;", userId);
                    if (completedMessageScenarioCount == 0)
                    {
                        resetMessageScenarioProgress = true;
                        if (useObjectiveNotificationPlayerPrefs)
                        {
                            resetMessageNotificationState = true;
                        }
                        else
                        {
                            db.Execute(@"
                                UPDATE objective_notification_state
                                SET seen = 0, sound_played = 0
                                WHERE user_id = ? AND objective_id = ?;
                            ", userId, MessageTaskStartedObjectiveId);
                        }
                    }
                }

                int completedPhoneCallScenarioCount = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM scenario_completions WHERE user_id = ? AND scenario_id = ?;",
                    userId,
                    PhoneCallScenarioCompletionScenarioId);
                int completedPostTestCount = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM assessments WHERE user_id = ? AND assessment_type = 'POST_TEST';",
                    userId);
                resetChecklistFinalReviewNotificationState =
                    completedPhoneCallScenarioCount > 0 && completedPostTestCount == 0;
                if (resetChecklistFinalReviewNotificationState && !useObjectiveNotificationPlayerPrefs)
                {
                    db.Execute(@"
                        UPDATE objective_notification_state
                        SET seen = 0, sound_played = 0
                        WHERE user_id = ? AND objective_id = ?;
                    ", userId, ChecklistFinalReviewObjectiveId);
                }
            });

            if (resetMessageScenarioProgress)
            {
                PlayerPrefs.DeleteKey(CreateMessageWorkItemReadPreferenceKey(userId));
                PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioFileDownloadedPreferencePrefix, userId));
                PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioFeedbackDismissedPreferencePrefix, userId));
                PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioStartUtcTicksPreferencePrefix, userId));
                PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioPendingOutcomePreferencePrefix, userId));
                PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioResponseTimeMillisecondsPreferencePrefix, userId));
                PlayerPrefs.Save();
            }

            if (useObjectiveNotificationPlayerPrefs)
            {
                if (resetChecklistNotificationState)
                {
                    string[] checklistObjectiveIds =
                    {
                        ChecklistTaskObjectiveId,
                        PreviousChecklistTaskObjectiveId,
                        LegacyChecklistTaskObjectiveId
                    };
                    for (int index = 0; index < checklistObjectiveIds.Length; index++)
                    {
                        string encodedObjectiveId = RegisterObjectiveNotificationId(
                            userId,
                            checklistObjectiveIds[index],
                            false);
                        PlayerPrefs.SetInt(
                            CreateObjectiveNotificationPreferenceKey(userId, encodedObjectiveId, "seen"),
                            0);
                        PlayerPrefs.SetInt(
                            CreateObjectiveNotificationPreferenceKey(userId, encodedObjectiveId, "sound_played"),
                            0);
                    }
                }
                if (resetScenarioNotificationState)
                {
                    if (!SetObjectiveNotificationPreferenceValue(userId, ScenarioTaskObjectiveId, "seen", 0, false) ||
                        !SetObjectiveNotificationPreferenceValue(userId, ScenarioTaskObjectiveId, "announced", 0, false) ||
                        !SetObjectiveNotificationPreferenceValue(userId, ScenarioTaskObjectiveId, "sound_played", 0, false))
                    {
                        throw new InvalidOperationException("The unfinished Email objective notification could not be reset.");
                    }
                }
                if (resetMessageNotificationState &&
                    (!SetObjectiveNotificationPreferenceValue(userId, MessageTaskStartedObjectiveId, "seen", 0, false) ||
                     !SetObjectiveNotificationPreferenceValue(userId, MessageTaskStartedObjectiveId, "sound_played", 0, false)))
                {
                    throw new InvalidOperationException("The unfinished Message objective notification could not be re-armed.");
                }
                if (resetChecklistFinalReviewNotificationState &&
                    (!SetObjectiveNotificationPreferenceValue(userId, ChecklistFinalReviewObjectiveId, "seen", 0, false) ||
                     !SetObjectiveNotificationPreferenceValue(userId, ChecklistFinalReviewObjectiveId, "sound_played", 0, false)))
                {
                    throw new InvalidOperationException("The unfinished final Checklist review notification could not be re-armed.");
                }
                if (resetScenarioEmailReadState &&
                    !SetScenarioEmailReadPreferenceValue(userId, ScenarioCompletionScenarioId, 0))
                {
                    throw new InvalidOperationException("The unfinished Email read state could not be reset.");
                }
                if (resetChecklistNotificationState || resetScenarioNotificationState ||
                    resetMessageNotificationState || resetScenarioEmailReadState ||
                    resetChecklistFinalReviewNotificationState)
                {
                    PlayerPrefs.Save();
                }
                if (resetChecklistNotificationState &&
                    (GetObjectiveNotificationPreferenceValue(userId, ChecklistTaskObjectiveId, "seen") != 0 ||
                     GetObjectiveNotificationPreferenceValue(userId, ChecklistTaskObjectiveId, "sound_played") != 0))
                {
                    throw new InvalidOperationException("The Checklist notification reset did not verify.");
                }
                if (resetScenarioNotificationState &&
                    (GetObjectiveNotificationPreferenceValue(userId, ScenarioTaskObjectiveId, "seen") != 0 ||
                     GetObjectiveNotificationPreferenceValue(userId, ScenarioTaskObjectiveId, "announced") != 0 ||
                     GetObjectiveNotificationPreferenceValue(userId, ScenarioTaskObjectiveId, "sound_played") != 0))
                {
                    throw new InvalidOperationException("The Email notification reset did not verify.");
                }
                if (resetMessageNotificationState &&
                    (GetObjectiveNotificationPreferenceValue(userId, MessageTaskStartedObjectiveId, "seen") != 0 ||
                     GetObjectiveNotificationPreferenceValue(userId, MessageTaskStartedObjectiveId, "sound_played") != 0))
                {
                    throw new InvalidOperationException("The Message notification re-arm did not verify.");
                }
                if (resetChecklistFinalReviewNotificationState &&
                    (GetObjectiveNotificationPreferenceValue(userId, ChecklistFinalReviewObjectiveId, "seen") != 0 ||
                     GetObjectiveNotificationPreferenceValue(userId, ChecklistFinalReviewObjectiveId, "sound_played") != 0))
                {
                    throw new InvalidOperationException("The final Checklist review notification re-arm did not verify.");
                }
            }
            else if (resetScenarioEmailReadState &&
                     !SetScenarioEmailReadPreferenceValue(userId, ScenarioCompletionScenarioId, 0))
            {
                throw new InvalidOperationException("The unfinished Email read state could not be reset.");
            }
            if (resetChecklistFinalReviewNotificationState &&
                (HasSeenObjective(userId, ChecklistFinalReviewObjectiveId) ||
                 HasPlayedObjectiveNotificationSound(userId, ChecklistFinalReviewObjectiveId)))
            {
                throw new InvalidOperationException("The final Checklist review notification state could not be reset.");
            }
            if (resetMessageScenarioProgress &&
                (PlayerPrefs.HasKey(CreateMessageWorkItemReadPreferenceKey(userId)) ||
                 PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioFileDownloadedPreferencePrefix, userId)) ||
                 PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioFeedbackDismissedPreferencePrefix, userId)) ||
                 PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioStartUtcTicksPreferencePrefix, userId)) ||
                 PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioPendingOutcomePreferencePrefix, userId)) ||
                 PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioResponseTimeMillisecondsPreferencePrefix, userId))))
            {
                throw new InvalidOperationException("The unfinished Message scenario progress could not be reset.");
            }
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to restore unfinished objective notifications for the new desktop session:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <param name="objectiveId">The stable ID of the objective.</param>
    /// <returns>True when the objective has been seen; otherwise, false.</returns>
    public bool HasSeenObjective(int userId, string objectiveId)
    {
        if (!IsDatabaseReady || !DoesProfileExist(userId) || string.IsNullOrWhiteSpace(objectiveId))
        {
            return false;
        }

        try
        {
            if (useObjectiveNotificationPlayerPrefs)
            {
                return GetObjectiveNotificationPreferenceValue(userId, objectiveId, "seen") == 1;
            }

            return GetObjectiveNotificationDatabaseFlag(userId, objectiveId, "seen") == 1;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to read objective notification seen state:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Marks a specific objective notification as seen for a profile.
    /// </summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <param name="objectiveId">The stable ID of the objective.</param>
    /// <returns>True when the seen state was saved; otherwise, false.</returns>
    public bool MarkObjectiveSeen(int userId, string objectiveId)
    {
        if (!IsDatabaseReady || userId <= 0 || string.IsNullOrWhiteSpace(objectiveId))
        {
            Debug.LogWarning("Cannot mark an objective seen without a ready database, valid profile, and objective ID.");
            return false;
        }

        try
        {
            if (!DoesProfileExist(userId))
            {
                return false;
            }
            if (useObjectiveNotificationPlayerPrefs)
            {
                return SetObjectiveNotificationPreferenceValue(userId, objectiveId, "seen", 1, true);
            }

            return SetObjectiveNotificationDatabaseFlag(userId, objectiveId, "seen", 1);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save objective notification seen state:\n" + ex);
            return false;
        }
    }

    /// <summary>Checks whether a profile has read the email for a mapped scenario.</summary>
    public bool HasReadScenarioEmail(int userId, string scenarioId)
    {
        int mappedScenarioId;
        if (!IsDatabaseReady || !DoesProfileExist(userId) || !TryMapScenarioId(scenarioId, out mappedScenarioId))
        {
            return false;
        }
        return GetScenarioEmailReadPreferenceValue(userId, scenarioId) == 1;
    }

    /// <summary>Marks a mapped scenario email as read for a profile.</summary>
    public bool MarkScenarioEmailRead(int userId, string scenarioId)
    {
        int mappedScenarioId;
        if (!IsDatabaseReady || !DoesProfileExist(userId) || !TryMapScenarioId(scenarioId, out mappedScenarioId))
        {
            return false;
        }
        try
        {
            return SetScenarioEmailReadPreferenceValue(userId, scenarioId, 1);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save scenario email read state:\n" + ex);
            return false;
        }
    }

    /// <summary>Checks whether a profile has opened the Message WorkMessage item.</summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>True when the WorkMessage item was opened; otherwise, false.</returns>
    public bool HasReadMessageWorkItem(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId))
        {
            return false;
        }

        try
        {
            return PlayerPrefs.GetInt(CreateMessageWorkItemReadPreferenceKey(userId), 0) == 1;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to read Message WorkMessage state:\n" + ex);
            return false;
        }
    }

    /// <summary>Marks the Message WorkMessage item as opened for a profile using PlayerPrefs.</summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <returns>True when the read state was saved and verified; otherwise, false.</returns>
    public bool MarkMessageWorkItemRead(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId))
        {
            Debug.LogWarning("Cannot mark the Message WorkMessage read without a ready database and valid profile.");
            return false;
        }

        try
        {
            string preferenceKey = CreateMessageWorkItemReadPreferenceKey(userId);
            PlayerPrefs.SetInt(preferenceKey, 1);
            PlayerPrefs.Save();
            return PlayerPrefs.GetInt(preferenceKey, 0) == 1;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save Message WorkMessage state:\n" + ex);
            return false;
        }
    }

    /// <summary>Gets the persisted UTC timestamp for the Message task presentation.</summary>
    public long GetMessageScenarioStartUtcTicks(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return 0L;
        long ticks;
        return long.TryParse(PlayerPrefs.GetString(
            CreateMessageScenarioPreferenceKey(MessageScenarioStartUtcTicksPreferencePrefix, userId), string.Empty), out ticks)
            ? ticks
            : 0L;
    }

    /// <summary>Persists the Message task presentation time for one profile.</summary>
    public bool SetMessageScenarioStartUtcTicks(int userId, long utcTicks)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId) || utcTicks <= 0L)
        {
            return false;
        }

        string key = CreateMessageScenarioPreferenceKey(MessageScenarioStartUtcTicksPreferencePrefix, userId);
        string value = utcTicks.ToString();
        PlayerPrefs.SetString(key, value);
        PlayerPrefs.Save();
        return string.Equals(PlayerPrefs.GetString(key, string.Empty), value, StringComparison.Ordinal);
    }

    /// <summary>Gets the staged Message decision awaiting a durable commit or feedback dismissal.</summary>
    public int GetMessageScenarioPendingOutcome(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return 0;
        return Mathf.Clamp(PlayerPrefs.GetInt(
            CreateMessageScenarioPreferenceKey(MessageScenarioPendingOutcomePreferencePrefix, userId), 0), 0, 3);
    }

    /// <summary>Persists a staged Message decision for retry and feedback restoration.</summary>
    public bool SetMessageScenarioPendingOutcome(int userId, int outcome)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId) || outcome < 0 || outcome > 3)
        {
            return false;
        }

        string key = CreateMessageScenarioPreferenceKey(MessageScenarioPendingOutcomePreferencePrefix, userId);
        PlayerPrefs.SetInt(key, outcome);
        PlayerPrefs.Save();
        return PlayerPrefs.GetInt(key, -1) == outcome;
    }

    /// <summary>Gets the elapsed Message response time captured at the final decision click.</summary>
    public long GetMessageScenarioResponseTimeMilliseconds(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return 0L;
        long milliseconds;
        return long.TryParse(PlayerPrefs.GetString(
            CreateMessageScenarioPreferenceKey(MessageScenarioResponseTimeMillisecondsPreferencePrefix, userId), string.Empty), out milliseconds)
            ? Math.Max(0L, milliseconds)
            : 0L;
    }

    /// <summary>Persists the Message response time so a pending outcome can survive a restart.</summary>
    public bool SetMessageScenarioResponseTimeMilliseconds(int userId, long milliseconds)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId) || milliseconds < 0L)
        {
            return false;
        }

        string key = CreateMessageScenarioPreferenceKey(MessageScenarioResponseTimeMillisecondsPreferencePrefix, userId);
        string value = milliseconds.ToString();
        PlayerPrefs.SetString(key, value);
        PlayerPrefs.Save();
        return string.Equals(PlayerPrefs.GetString(key, string.Empty), value, StringComparison.Ordinal);
    }

    /// <summary>Checks whether the Message mission file has been downloaded for a profile.</summary>
    public bool HasDownloadedMessageScenarioFile(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;
        return PlayerPrefs.GetInt(
            CreateMessageScenarioPreferenceKey(MessageScenarioFileDownloadedPreferencePrefix, userId), 0) == 1;
    }

    /// <summary>Persists that the Message mission file was downloaded for a profile.</summary>
    public bool MarkMessageScenarioFileDownloaded(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;
        string key = CreateMessageScenarioPreferenceKey(MessageScenarioFileDownloadedPreferencePrefix, userId);
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        return PlayerPrefs.GetInt(key, 0) == 1;
    }

    /// <summary>Checks whether the Message scenario feedback dialog has been dismissed.</summary>
    public bool HasDismissedMessageScenarioFeedback(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;
        return PlayerPrefs.GetInt(
            CreateMessageScenarioPreferenceKey(MessageScenarioFeedbackDismissedPreferencePrefix, userId), 0) == 1;
    }

    /// <summary>Persists dismissal state for the Message scenario feedback dialog.</summary>
    public bool SetMessageScenarioFeedbackDismissed(int userId, bool dismissed)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;
        string key = CreateMessageScenarioPreferenceKey(MessageScenarioFeedbackDismissedPreferencePrefix, userId);
        int value = dismissed ? 1 : 0;
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
        return PlayerPrefs.GetInt(key, -1) == value;
    }

    /// <summary>Persists dismissal of a Message scenario feedback dialog for a profile.</summary>
    public bool MarkMessageScenarioFeedbackDismissed(int userId)
    {
        return SetMessageScenarioFeedbackDismissed(userId, true);
    }

    /// <summary>Checks whether the Email scenario feedback dialog has been dismissed.</summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>True when the profile dismissed the Email scenario feedback; otherwise, false.</returns>
    public bool HasDismissedEmailScenarioFeedback(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;
        return PlayerPrefs.GetInt(CreateEmailScenarioPreferenceKey(userId), 0) == 1;
    }

    /// <summary>Persists dismissal of the Email scenario feedback dialog for a profile.</summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <returns>True when the dismissal state was saved and verified; otherwise, false.</returns>
    public bool MarkEmailScenarioFeedbackDismissed(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;
        string key = CreateEmailScenarioPreferenceKey(userId);
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        return PlayerPrefs.GetInt(key, 0) == 1;
    }

    /// <summary>Clears the per-profile Message scenario timer and transient decision preferences.</summary>
    public void ClearMessageScenarioTransientPreferences(int userId)
    {
        if (userId <= 0) return;
        PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioStartUtcTicksPreferencePrefix, userId));
        PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioPendingOutcomePreferencePrefix, userId));
        PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioResponseTimeMillisecondsPreferencePrefix, userId));
        PlayerPrefs.Save();
    }

    /// <summary>Gets the persisted UTC timestamp for a Phone Call scenario presentation.</summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>The persisted positive UTC tick value, or zero when unavailable.</returns>
    public long GetPhoneCallScenarioStartUtcTicks(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return 0L;
        long ticks;
        return long.TryParse(PlayerPrefs.GetString(
            CreateMessageScenarioPreferenceKey(PhoneCallScenarioStartUtcTicksPreferencePrefix, userId), string.Empty), out ticks) && ticks > 0L
            ? ticks
            : 0L;
    }

    /// <summary>Persists the Phone Call scenario presentation time for one profile.</summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <param name="utcTicks">The positive UTC tick value to persist.</param>
    /// <returns>True when the timestamp was saved and verified; otherwise, false.</returns>
    public bool SetPhoneCallScenarioStartUtcTicks(int userId, long utcTicks)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId) || utcTicks <= 0L)
        {
            return false;
        }

        string key = CreateMessageScenarioPreferenceKey(PhoneCallScenarioStartUtcTicksPreferencePrefix, userId);
        string value = utcTicks.ToString();
        PlayerPrefs.SetString(key, value);
        PlayerPrefs.Save();
        return string.Equals(PlayerPrefs.GetString(key, string.Empty), value, StringComparison.Ordinal);
    }

    /// <summary>Gets the staged Phone Call decision awaiting a durable commit or feedback dismissal.</summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>The staged outcome, clamped to the supported range of zero through three.</returns>
    public int GetPhoneCallScenarioPendingOutcome(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return 0;
        return Mathf.Clamp(PlayerPrefs.GetInt(
            CreateMessageScenarioPreferenceKey(PhoneCallScenarioPendingOutcomePreferencePrefix, userId), 0), 0, 3);
    }

    /// <summary>Persists a staged Phone Call decision for retry and feedback restoration.</summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <param name="outcome">The staged outcome, from zero through three.</param>
    /// <returns>True when the outcome was saved and verified; otherwise, false.</returns>
    public bool SetPhoneCallScenarioPendingOutcome(int userId, int outcome)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId) || outcome < 0 || outcome > 3)
        {
            return false;
        }

        string key = CreateMessageScenarioPreferenceKey(PhoneCallScenarioPendingOutcomePreferencePrefix, userId);
        PlayerPrefs.SetInt(key, outcome);
        PlayerPrefs.Save();
        return PlayerPrefs.GetInt(key, -1) == outcome;
    }

    /// <summary>Gets the elapsed Phone Call response time captured at the final decision click.</summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>The persisted non-negative response time in milliseconds, or zero when unavailable.</returns>
    public long GetPhoneCallScenarioResponseTimeMilliseconds(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return 0L;
        long milliseconds;
        return long.TryParse(PlayerPrefs.GetString(
            CreateMessageScenarioPreferenceKey(PhoneCallScenarioResponseTimeMillisecondsPreferencePrefix, userId), string.Empty), out milliseconds)
            ? Math.Max(0L, milliseconds)
            : 0L;
    }

    /// <summary>Persists the Phone Call response time so a pending outcome can survive a restart.</summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <param name="milliseconds">The non-negative response time to persist.</param>
    /// <returns>True when the response time was saved and verified; otherwise, false.</returns>
    public bool SetPhoneCallScenarioResponseTimeMilliseconds(int userId, long milliseconds)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId) || milliseconds < 0L)
        {
            return false;
        }

        string key = CreateMessageScenarioPreferenceKey(PhoneCallScenarioResponseTimeMillisecondsPreferencePrefix, userId);
        string value = milliseconds.ToString();
        PlayerPrefs.SetString(key, value);
        PlayerPrefs.Save();
        return string.Equals(PlayerPrefs.GetString(key, string.Empty), value, StringComparison.Ordinal);
    }

    /// <summary>Checks whether the Phone Call scenario feedback dialog has been dismissed.</summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>True when the profile dismissed the feedback; otherwise, false.</returns>
    public bool HasDismissedPhoneCallScenarioFeedback(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;
        return PlayerPrefs.GetInt(
            CreateMessageScenarioPreferenceKey(PhoneCallScenarioFeedbackDismissedPreferencePrefix, userId), 0) == 1;
    }

    /// <summary>Persists dismissal state for the Phone Call scenario feedback dialog.</summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <param name="dismissed">Whether the feedback dialog has been dismissed.</param>
    /// <returns>True when the dismissal state was saved and verified; otherwise, false.</returns>
    public bool SetPhoneCallScenarioFeedbackDismissed(int userId, bool dismissed)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;
        string key = CreateMessageScenarioPreferenceKey(PhoneCallScenarioFeedbackDismissedPreferencePrefix, userId);
        int value = dismissed ? 1 : 0;
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
        return PlayerPrefs.GetInt(key, -1) == value;
    }

    /// <summary>Clears the per-profile Phone Call scenario transient preferences.</summary>
    /// <param name="userId">The database ID of the profile whose preferences to clear.</param>
    /// <returns>True when all transient keys were removed and verified; otherwise, false.</returns>
    public bool ClearPhoneCallScenarioTransientPreferences(int userId)
    {
        if (!IsDatabaseReady || userId <= 0 || !DoesProfileExist(userId)) return false;

        string startKey = CreateMessageScenarioPreferenceKey(PhoneCallScenarioStartUtcTicksPreferencePrefix, userId);
        string outcomeKey = CreateMessageScenarioPreferenceKey(PhoneCallScenarioPendingOutcomePreferencePrefix, userId);
        string responseTimeKey = CreateMessageScenarioPreferenceKey(PhoneCallScenarioResponseTimeMillisecondsPreferencePrefix, userId);
        PlayerPrefs.DeleteKey(startKey);
        PlayerPrefs.DeleteKey(outcomeKey);
        PlayerPrefs.DeleteKey(responseTimeKey);
        PlayerPrefs.Save();
        return !PlayerPrefs.HasKey(startKey) && !PlayerPrefs.HasKey(outcomeKey) &&
            !PlayerPrefs.HasKey(responseTimeKey);
    }

    /// <summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <param name="objectiveId">The stable ID of the objective.</param>
    /// <returns>True when the notification sound has played; otherwise, false.</returns>
    public bool HasPlayedObjectiveNotificationSound(int userId, string objectiveId)
    {
        if (!IsDatabaseReady || !DoesProfileExist(userId) || string.IsNullOrWhiteSpace(objectiveId))
        {
            return false;
        }

        try
        {
            if (useObjectiveNotificationPlayerPrefs)
            {
                return GetObjectiveNotificationPreferenceValue(userId, objectiveId, "sound_played") == 1;
            }

            return GetObjectiveNotificationDatabaseFlag(userId, objectiveId, "sound_played") == 1;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to read objective notification sound state:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Marks the notification sound for a specific objective as played for a profile.
    /// </summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <param name="objectiveId">The stable ID of the objective.</param>
    /// <returns>True when the sound-played state was saved; otherwise, false.</returns>
    public bool MarkObjectiveNotificationSoundPlayed(int userId, string objectiveId)
    {
        if (!IsDatabaseReady || userId <= 0 || string.IsNullOrWhiteSpace(objectiveId))
        {
            Debug.LogWarning("Cannot mark an objective notification sound played without a ready database, valid profile, and objective ID.");
            return false;
        }

        try
        {
            if (!DoesProfileExist(userId))
            {
                return false;
            }
            if (useObjectiveNotificationPlayerPrefs)
            {
                return SetObjectiveNotificationPreferenceValue(userId, objectiveId, "sound_played", 1, true);
            }

            return SetObjectiveNotificationDatabaseFlag(userId, objectiveId, "sound_played", 1);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save objective notification sound state:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Marks a specific objective notification as announced for a profile.
    /// </summary>
    /// <param name="userId">The database ID of the profile to update.</param>
    /// <param name="objectiveId">The stable ID of the objective.</param>
    /// <returns>True when the announced state was saved; otherwise, false.</returns>
    public bool MarkObjectiveNotificationAnnounced(int userId, string objectiveId)
    {
        if (!IsDatabaseReady || userId <= 0 || string.IsNullOrWhiteSpace(objectiveId))
        {
            Debug.LogWarning("Cannot mark an objective notification announced without a ready database, valid profile, and objective ID.");
            return false;
        }

        try
        {
            if (!DoesProfileExist(userId))
            {
                return false;
            }
            if (useObjectiveNotificationPlayerPrefs)
            {
                return SetObjectiveNotificationPreferenceValue(userId, objectiveId, "announced", 1, true);
            }

            return SetObjectiveNotificationDatabaseFlag(userId, objectiveId, "announced", 1);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save objective notification announced state:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Checks whether a profile has announced at least one objective notification.
    /// </summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>True when any objective notification has been announced; otherwise, false.</returns>
    public bool HasAnyObjectiveNotificationBeenAnnounced(int userId)
    {
        if (!IsDatabaseReady || !DoesProfileExist(userId))
        {
            return false;
        }

        try
        {
            if (useObjectiveNotificationPlayerPrefs)
            {
                foreach (string encodedObjectiveId in ReadObjectiveNotificationIndex(userId))
                {
                    if (PlayerPrefs.GetInt(CreateObjectiveNotificationPreferenceKey(userId, encodedObjectiveId, "announced"), 0) == 1)
                    {
                        return true;
                    }
                }
                return false;
            }

            int announcedCount = db.ExecuteScalar<int>(@"
                SELECT COUNT(*)
                FROM objective_notification_state
                WHERE user_id = ? AND announced = 1;
            ", userId);

            return announcedCount > 0;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to check whether any objective notification was announced:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Checks whether a profile has announced a specific objective notification.
    /// </summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <param name="objectiveId">The stable ID of the objective.</param>
    /// <returns>True when that objective notification has been announced; otherwise, false.</returns>
    public bool HasObjectiveNotificationBeenAnnounced(int userId, string objectiveId)
    {
        if (!IsDatabaseReady || userId <= 0 || string.IsNullOrWhiteSpace(objectiveId))
        {
            return false;
        }

        try
        {
            if (useObjectiveNotificationPlayerPrefs)
            {
                return GetObjectiveNotificationPreferenceValue(userId, objectiveId, "announced") == 1;
            }

            return GetObjectiveNotificationDatabaseFlag(userId, objectiveId, "announced") == 1;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to read objective notification announced state:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Checks whether a profile has seen at least one objective notification.
    /// </summary>
    /// <param name="userId">The database ID of the profile to check.</param>
    /// <returns>True when any objective has been seen; otherwise, false.</returns>
    public bool HasSeenAnyObjective(int userId)
    {
        if (!IsDatabaseReady || userId <= 0)
        {
            return false;
        }

        try
        {
            if (useObjectiveNotificationPlayerPrefs)
            {
                foreach (string encodedObjectiveId in ReadObjectiveNotificationIndex(userId))
                {
                    if (PlayerPrefs.GetInt(CreateObjectiveNotificationPreferenceKey(userId, encodedObjectiveId, "seen"), 0) == 1)
                    {
                        return true;
                    }
                }
                return false;
            }

            int seenCount = db.ExecuteScalar<int>(@"
                SELECT COUNT(*)
                FROM objective_notification_state
                WHERE user_id = ? AND seen = 1;
            ", userId);

            return seenCount > 0;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to check whether any objective has been seen:\n" + ex);
            return false;
        }
    }

    // Desktop tutorial visibility is determined by its saved per-profile completion flag.

    public List<DatabaseUser> GetAllUsers()
    {
        if (!IsDatabaseReady)
        {
            Debug.LogError(
                "Database is not ready."
            );

            return new List<DatabaseUser>();
        }

        try
        {
            return db.Query<DatabaseUser>(@"
            SELECT
                user_id,
                nickname,
                created_at,
                slot_no
            FROM users
            WHERE status = 1
            ORDER BY slot_no ASC
        ");
        }
        catch (Exception ex)
        {
            Debug.LogError(
                "Failed to load users:\n" + ex
            );

            return new List<DatabaseUser>();
        }
    }

    /// <summary>
    /// Compacts active profiles into consecutive one-based slots while retaining their database data.
    /// </summary>
    /// <returns>True when active profile slots are compacted; otherwise, false.</returns>
    public bool CompactActiveProfileSlots()
    {
        if (!IsDatabaseReady)
        {
            Debug.LogError("Database is not ready.");
            return false;
        }

        try
        {
            db.RunInTransaction(() => CompactActiveProfileSlotsInCurrentTransaction());
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to compact active profile slots:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Deactivates the active profile in the specified one-based slot while retaining its database data.
    /// </summary>
    /// <param name="databaseSlotIndex">The profile slot index, from 1 to 3.</param>
    /// <returns>True when the profile was deactivated; otherwise, false.</returns>
    public bool DeleteProfileBySlot(int databaseSlotIndex)
    {
        if (!IsDatabaseReady)
        {
            Debug.LogError("Database is not ready.");
            return false;
        }

        if (databaseSlotIndex < 1 || databaseSlotIndex > 3)
        {
            Debug.LogError("Invalid profile slot: " + databaseSlotIndex);
            return false;
        }

        try
        {
            int userId = db.ExecuteScalar<int>(@"
                SELECT COALESCE(
                    (SELECT user_id FROM users WHERE slot_no = ? AND status = 1 LIMIT 1),
                    0
                );
            ", databaseSlotIndex);

            if (userId <= 0)
            {
                Debug.LogWarning("No player profile exists in slot " + databaseSlotIndex + ".");
                return false;
            }

            bool deletingCurrentProfile = userId == CurrentUserId;
            if (deletingCurrentProfile)
            {
                FlushPlayTime();
                if (pendingPlayTimeSeconds > 0d)
                {
                    Debug.LogError("Could not flush pending play time; profile deactivation was canceled.");
                    return false;
                }
            }

            db.RunInTransaction(() =>
            {
                int updatedRows = db.Execute(
                    "UPDATE users SET status = 0 WHERE user_id = ? AND status = 1;",
                    userId
                );

                if (updatedRows != 1)
                {
                    throw new InvalidOperationException(
                        "Expected to deactivate exactly one active user profile, but updated " + updatedRows + "."
                    );
                }

                CompactActiveProfileSlotsInCurrentTransaction();
            });

            if (!ClearProfileGameStatePreferences(userId) || !ClearPreTestDraftPreferences(userId))
            {
                throw new InvalidOperationException("Profile preferences could not be cleared after deactivation.");
            }

            if (deletingCurrentProfile)
            {
                isTrackingPlayTime = false;
                pendingPlayTimeSeconds = 0d;
                playTimeSaveElapsedSeconds = 0f;
                CurrentUserId = 0;
                CurrentRunId = 0;
                CurrentNickname = null;
            }

            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to deactivate profile in slot " + databaseSlotIndex + ":\n" + ex);
            return false;
        }
    }

    private void CompactActiveProfileSlotsInCurrentTransaction()
    {
        List<DatabaseUser> activeUsers = db.Query<DatabaseUser>(@"
            SELECT user_id, slot_no
            FROM users
            WHERE status = 1
            ORDER BY slot_no ASC;
        ");

        for (int index = 0; index < activeUsers.Count; index++)
        {
            DatabaseUser user = activeUsers[index];
            int targetSlot = index + 1;

            if (user.slot_no == targetSlot)
            {
                continue;
            }

            if (user.slot_no < targetSlot)
            {
                throw new InvalidOperationException(
                    "Active profile slots are not in ascending order; compaction would require a non-lower slot update."
                );
            }

            // Moving ascending into a lower slot is safe with the active-slot unique index:
            // each target is vacant or was freed by an earlier profile in this loop.
            int updatedRows = db.Execute(
                "UPDATE users SET slot_no = ? WHERE user_id = ? AND slot_no = ? AND status = 1;",
                targetSlot,
                user.user_id,
                user.slot_no
            );

            if (updatedRows != 1)
            {
                throw new InvalidOperationException(
                    "Expected to move exactly one active user profile from slot " + user.slot_no +
                    " to slot " + targetSlot + ", but updated " + updatedRows + "."
                );
            }
        }

        List<DatabaseUser> compactedUsers = db.Query<DatabaseUser>(@"
            SELECT user_id, slot_no
            FROM users
            WHERE status = 1
            ORDER BY slot_no ASC;
        ");

        for (int index = 0; index < compactedUsers.Count; index++)
        {
            if (compactedUsers[index].slot_no != index + 1)
            {
                throw new InvalidOperationException("Active profile slots were not compacted into consecutive slots.");
            }
        }
    }

    private static void ClearMigrationConflictResolutionMarkers(List<UserMigrationSnapshot> profiles)
    {
        foreach (UserMigrationSnapshot profile in profiles)
        {
            foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
            {
                PlayerPrefs.DeleteKey(CreateMigrationConflictResolutionKey(definition.StateName, profile.user_id));
            }
        }

        PlayerPrefs.Save();
    }

    private static bool ClearProfileGameStatePreferences(int userId)
    {
        if (userId <= 0)
        {
            return false;
        }

        foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
        {
            PlayerPrefs.DeleteKey(CreateGameStatePreferenceKey(definition.StateName, userId));
            PlayerPrefs.DeleteKey(CreateMigrationConflictResolutionKey(definition.StateName, userId));
        }

        PlayerPrefs.DeleteKey(CreateProfileRunGenerationPreferenceKey(userId));
        PlayerPrefs.DeleteKey(CreateProfileRunActivePreferenceKey(userId));
        PlayerPrefs.DeleteKey(CreateMessageWorkItemReadPreferenceKey(userId));
        PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioStartUtcTicksPreferencePrefix, userId));
        PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioPendingOutcomePreferencePrefix, userId));
        PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioResponseTimeMillisecondsPreferencePrefix, userId));
        PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioFileDownloadedPreferencePrefix, userId));
        PlayerPrefs.DeleteKey(CreateMessageScenarioPreferenceKey(MessageScenarioFeedbackDismissedPreferencePrefix, userId));
        PlayerPrefs.DeleteKey(CreateEmailScenarioPreferenceKey(userId));
        PlayerPrefs.DeleteKey(ScenarioHintPreferencePrefix + userId);
        PlayerPrefs.DeleteKey(HintIntroductionCompletedPreferencePrefix + userId);
        PlayerPrefs.DeleteKey(HintIntroductionSeenSessionPreferencePrefix + userId);

        string[] scenarioIds =
        {
            ScenarioCompletionScenarioId,
            SchemaV3ScenarioCompletionScenarioId,
            LegacyScenarioCompletionScenarioId,
            "1", "2", "3"
        };
        foreach (string scenarioId in scenarioIds)
        {
            PlayerPrefs.DeleteKey(CreateScenarioEmailReadPreferenceKey(userId, scenarioId));
        }

        if (!ClearObjectiveNotificationPreferences(userId))
        {
            return false;
        }

        PlayerPrefs.Save();
        foreach (GameStateMigrationDefinition definition in GameStateMigrationDefinitions)
        {
            if (PlayerPrefs.HasKey(CreateGameStatePreferenceKey(definition.StateName, userId)) ||
                PlayerPrefs.HasKey(CreateMigrationConflictResolutionKey(definition.StateName, userId)))
            {
                Debug.LogError("Could not clear saved game-state preferences for profile " + userId + ".");
                return false;
            }
        }

        if (PlayerPrefs.HasKey(CreateProfileRunGenerationPreferenceKey(userId)) ||
            PlayerPrefs.HasKey(CreateProfileRunActivePreferenceKey(userId)) ||
            PlayerPrefs.HasKey(CreateMessageWorkItemReadPreferenceKey(userId)) ||
            PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioStartUtcTicksPreferencePrefix, userId)) ||
            PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioPendingOutcomePreferencePrefix, userId)) ||
            PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioResponseTimeMillisecondsPreferencePrefix, userId)) ||
            PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioFileDownloadedPreferencePrefix, userId)) ||
            PlayerPrefs.HasKey(CreateMessageScenarioPreferenceKey(MessageScenarioFeedbackDismissedPreferencePrefix, userId)) ||
            PlayerPrefs.HasKey(CreateEmailScenarioPreferenceKey(userId)) ||
            PlayerPrefs.HasKey(ScenarioHintPreferencePrefix + userId) ||
            PlayerPrefs.HasKey(HintIntroductionCompletedPreferencePrefix + userId) ||
            PlayerPrefs.HasKey(HintIntroductionSeenSessionPreferencePrefix + userId))
        {
            Debug.LogError("Could not clear all transient profile preferences for profile " + userId + ".");
            return false;
        }

        foreach (string scenarioId in scenarioIds)
        {
            if (PlayerPrefs.HasKey(CreateScenarioEmailReadPreferenceKey(userId, scenarioId)))
            {
                Debug.LogError("Could not clear scenario-read preferences for profile " + userId + ".");
                return false;
            }
        }

        return true;
    }

    private static bool ClearObjectiveNotificationPreferences(int userId)
    {
        if (userId <= 0)
        {
            return false;
        }

        string indexKey = CreateObjectiveNotificationIndexPreferenceKey(userId);
        try
        {
            HashSet<string> registeredIds = ReadObjectiveNotificationIndex(userId);
            HashSet<string> encodedIdsToClear = new HashSet<string>(registeredIds, StringComparer.Ordinal);
            string[] knownObjectiveIds =
            {
                ChecklistTaskObjectiveId,
                PreviousChecklistTaskObjectiveId,
                LegacyChecklistTaskObjectiveId,
                ScenarioTaskObjectiveId,
                PreviousScenarioTaskObjectiveId,
                LegacyScenarioTaskObjectiveId,
                ScenarioCompletionObjectiveId,
                LegacyScenarioCompletionObjectiveId,
                "checklist-final-review",
                "message-task-started",
                "message-task-completed",
                "phone-call-completed"
            };
            foreach (string objectiveId in knownObjectiveIds)
            {
                encodedIdsToClear.Add(EncodeObjectiveId(objectiveId));
            }

            string[] objectiveStates = { "seen", "sound_played", "announced" };
            foreach (string encodedObjectiveId in encodedIdsToClear)
            {
                foreach (string objectiveState in objectiveStates)
                {
                    PlayerPrefs.DeleteKey(CreateObjectiveNotificationPreferenceKey(
                        userId, encodedObjectiveId, objectiveState));
                }
            }

            PlayerPrefs.DeleteKey(indexKey);
            PlayerPrefs.Save();

            if (PlayerPrefs.HasKey(indexKey))
            {
                Debug.LogError("Could not clear the objective notification ID registry for profile " + userId + ".");
                return false;
            }

            foreach (string encodedObjectiveId in encodedIdsToClear)
            {
                foreach (string objectiveState in objectiveStates)
                {
                    if (PlayerPrefs.HasKey(CreateObjectiveNotificationPreferenceKey(
                            userId, encodedObjectiveId, objectiveState)))
                    {
                        Debug.LogError("Could not clear objective notification preferences for profile " + userId + ".");
                        return false;
                    }
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Could not clear objective notification preferences for profile " + userId + ":\n" + ex);
            return false;
        }
    }

    /// <summary>Starts a fresh profile-scoped run while preserving saved progress.</summary>
    public bool TrySelectProfileBySlot(int databaseSlotIndex)
    {
        if (!IsDatabaseReady || db == null || databaseSlotIndex < 1 || databaseSlotIndex > 3)
        {
            Debug.LogError("Database is not ready or the profile slot is invalid.");
            return false;
        }

        List<DatabaseUser> users;
        try
        {
            users = db.Query<DatabaseUser>(@"
                SELECT user_id, nickname, created_at, slot_no
                FROM users WHERE slot_no = ? AND status = 1 LIMIT 1;
            ", databaseSlotIndex);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load the selected player profile:\n" + ex);
            return false;
        }
        if (users.Count == 0)
        {
            Debug.LogWarning("No player profile exists in slot " + databaseSlotIndex + ".");
            return false;
        }

        int previousUserId = CurrentUserId;
        int previousRunId = CurrentRunId;
        string previousNickname = CurrentNickname;
        StopPlayTimeTracking();
        CloseCurrentProfileRun();
        DatabaseUser selectedUser = users[0];
        try
        {
            db.RunInTransaction(() =>
            {
                if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ? AND slot_no = ? AND status = 1;",
                        selectedUser.user_id, databaseSlotIndex) != 1)
                {
                    throw new InvalidOperationException("The selected profile no longer occupies the requested slot.");
                }
                int progressRows = db.Execute(@"
                    UPDATE progress SET last_played = ? WHERE user_id = ?;
                ", DateTime.UtcNow.ToString("o"), selectedUser.user_id);
                if (progressRows != 1)
                {
                    throw new InvalidOperationException("The selected profile has no progress row.");
                }
            });

            CurrentUserId = selectedUser.user_id;
            CurrentNickname = selectedUser.nickname;
            StartProfileRun(CurrentUserId);
            BeginPlayTimeTracking();
            Debug.Log("Selected profile: " + CurrentNickname + " (User ID: " + CurrentUserId + ", Run ID: " + CurrentRunId + ")");
            return true;
        }
        catch (Exception ex)
        {
            if (previousUserId > 0 && previousRunId > 0)
            {
                CurrentUserId = previousUserId;
                CurrentNickname = previousNickname;
                int savedGeneration = PlayerPrefs.GetInt(CreateProfileRunGenerationPreferenceKey(previousUserId), 0);
                if (savedGeneration == previousRunId)
                {
                    CurrentRunId = previousRunId;
                    PlayerPrefs.SetInt(CreateProfileRunActivePreferenceKey(previousUserId), 1);
                    PlayerPrefs.Save();
                }
                else
                {
                    StartProfileRun(previousUserId);
                }
                BeginPlayTimeTracking();
            }
            else
            {
                CurrentUserId = 0;
                CurrentRunId = 0;
                CurrentNickname = null;
                isTrackingPlayTime = false;
            }
            Debug.LogError("Failed to start a run for the selected profile:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// <param name="databaseSlotIndex">The one-based database slot, from 1 to 3.</param>
    /// <returns>The profile summary, or null when the slot is empty or the query fails.</returns>
    public DatabaseProfileSummary GetProfileSummaryBySlot(int databaseSlotIndex)
    {
        if (!IsDatabaseReady || databaseSlotIndex < 1 || databaseSlotIndex > 3)
        {
            return null;
        }

        try
        {
            List<DatabaseProfileSummary> profiles = db.Query<DatabaseProfileSummary>(@"
                SELECT
                    u.user_id AS user_id,
                    u.nickname AS nickname,
                    p.last_played AS last_played,
                    p.checkpoint AS checkpoint,
                    COALESCE(p.progress_percent, 0) AS progress_percent,
                    COALESCE(p.play_time, 0) AS play_time
                FROM users u
                LEFT JOIN progress p ON p.user_id = u.user_id
                WHERE u.slot_no = ? AND u.status = 1
                LIMIT 1;
            ", databaseSlotIndex);

            return profiles.Count > 0 ? profiles[0] : null;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load profile summary:\n" + ex);
            return null;
        }
    }

    /// <summary>
    /// Saves the current profile's latest checkpoint and overall completion percentage.
    /// Call this when a meaningful checkpoint or objective is completed.
    /// </summary>
    /// <param name="checkpointId">A stable checkpoint identifier, typically the scene name.</param>
    /// <param name="overallProgressPercent">Overall game completion from 0 to 100.</param>
    /// <returns>True when the checkpoint and completion percentage were saved.</returns>
    public bool SaveProgressCheckpoint(string checkpointId, float overallProgressPercent)
    {
        int userId = CurrentUserId;
        int runId = CurrentRunId;
        if (!IsDatabaseReady || userId <= 0 || runId <= 0 || string.IsNullOrWhiteSpace(checkpointId) ||
            float.IsNaN(overallProgressPercent) || float.IsInfinity(overallProgressPercent) ||
            !IsCurrentProfileRun(userId, runId))
        {
            Debug.LogWarning("Cannot save progress without the active profile run and a valid checkpoint/progress value.");
            return false;
        }
        FlushPlayTime();
        float progressPercent = Mathf.Clamp(overallProgressPercent, 0f, 100f);
        string now = DateTime.UtcNow.ToString("o");
        try
        {
            int updatedRows = 0;
            db.RunInTransaction(() =>
            {
                if (!CanWriteForActiveProfile(userId, runId))
                {
                    throw new InvalidOperationException("Checkpoint writes require the current profile run.");
                }
                updatedRows = db.Execute(@"
                    UPDATE progress SET checkpoint = ?, progress_percent = ?, last_played = ?
                    WHERE user_id = ?;
                ", checkpointId.Trim(), progressPercent, now, userId);
                if (updatedRows != 1)
                {
                    throw new InvalidOperationException("Checkpoint write did not match a profile progress row.");
                }
            });
            return updatedRows == 1;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save checkpoint progress:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Saves the active scene name as the checkpoint with the supplied overall completion percentage.
    /// </summary>
    /// <param name="overallProgressPercent">Overall game completion from 0 to 100.</param>
    /// <returns>True when the current scene checkpoint was saved.</returns>
    public bool SaveCurrentSceneProgress(float overallProgressPercent)
    {
        string sceneName = SceneManager.GetActiveScene().name;
        return SaveProgressCheckpoint(sceneName, overallProgressPercent);
    }

    // =========================================================
    // NEW GAME
    // =========================================================

    public bool CreateNewGame(string nickname, int slotIndex)
    {
        if (!IsDatabaseReady || string.IsNullOrWhiteSpace(nickname) || slotIndex < 1 || slotIndex > 3 || IsSlotOccupied(slotIndex))
        {
            Debug.LogError("A ready database, valid nickname, and free profile slot are required.");
            return false;
        }
        nickname = nickname.Trim();
        if (nickname.Length > MaximumNicknameLength)
        {
            Debug.LogError("Nickname cannot exceed " + MaximumNicknameLength + " characters.");
            return false;
        }
        try
        {
            int newUserId = 0;
            string now = DateTime.UtcNow.ToString("o");
            db.RunInTransaction(() =>
            {
                db.Execute("INSERT INTO users (nickname, created_at, slot_no) VALUES (?, ?, ?);", nickname, now, slotIndex);
                newUserId = (int)db.ExecuteScalar<long>("SELECT last_insert_rowid();");
                db.Execute(@"
                    INSERT INTO progress (user_id, checkpoint, score, last_played, progress_percent, play_time)
                    VALUES (?, ?, 0, ?, 0, 0);
                ", newUserId, InitialProfileCheckpointId, now);

                if (newUserId <= 0 ||
                    !ClearProfileGameStatePreferences(newUserId) ||
                    !ClearPreTestDraftPreferences(newUserId))
                {
                    throw new InvalidOperationException(
                        "Stale saved state could not be cleared for the newly allocated profile ID " + newUserId + ".");
                }
            });

            StopPlayTimeTracking();
            CloseCurrentProfileRun();
            CurrentUserId = newUserId;
            CurrentNickname = nickname;
            StartProfileRun(newUserId);
            BeginPlayTimeTracking();
            Debug.Log("Created profile " + CurrentNickname + " (User ID: " + CurrentUserId + ", Run ID: " + CurrentRunId + ").");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to create new game:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// <param name="userId">The database ID of the user to check.</param>
    /// <returns>True when the user has a PRE_TEST assessment; otherwise, false.</returns>
    public bool HasCompletedPreTest(int userId)
    {
        if (!IsDatabaseReady || userId <= 0)
        {
            return false;
        }

        try
        {
            int count = db.ExecuteScalar<int>(@"
                SELECT COUNT(*)
                FROM assessments
                WHERE user_id = ? AND assessment_type = 'PRE_TEST';
            ", userId);
            bool hasCompletedPreTest = count > 0;
            if (hasCompletedPreTest)
            {
                ClearPreTestDraftPreferences(userId);
            }

            return hasCompletedPreTest;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to check pre-test completion:\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Validates the selected profile's active session and clears unfinished assessment drafts before a fresh desktop session.
    /// </summary>
    /// <returns>True when the current profile and session are valid and its draft state is ready.</returns>
    public bool PrepareCurrentProfileForFreshChecklistSession()
    {
        if (!IsDatabaseReady || db == null || CurrentUserId <= 0 || CurrentRunId <= 0 ||
            !IsCurrentProfileRun(CurrentUserId, CurrentRunId))
        {
            Debug.LogError("Cannot prepare a Checklist without a valid active profile run.");
            return false;
        }

        int completedPreTestCount;
        try
        {
            completedPreTestCount = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM assessments WHERE user_id = ? AND assessment_type = 'PRE_TEST';",
                CurrentUserId);
        }
        catch (Exception ex)
        {
            Debug.LogError("Could not check whether the pre-test is complete before starting a fresh Checklist session:\n" + ex);
            return false;
        }

        if (completedPreTestCount == 0 && !ClearPreTestDraftPreferences(CurrentUserId))
        {
            Debug.LogError("Cannot start a fresh Checklist session because unfinished pre-test answers could not be cleared.");
            return false;
        }

        try
        {
            int completedPhoneCallScenarioCount = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM scenario_completions WHERE user_id = ? AND scenario_id = ?;",
                CurrentUserId,
                PhoneCallScenarioCompletionScenarioId);
            int completedPostTestCount = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM assessments WHERE user_id = ? AND assessment_type = 'POST_TEST';",
                CurrentUserId);
            if (completedPhoneCallScenarioCount > 0 && completedPostTestCount == 0 &&
                !ClearPostTestDraftPreferences(CurrentUserId))
            {
                Debug.LogError("Cannot start a fresh Checklist session because unfinished post-test answers could not be cleared.");
                return false;
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("Could not prepare unfinished post-test answers for a fresh desktop session:\n" + ex);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Loads the saved score from a player's PRE_TEST assessment.
    /// </summary>
    /// <param name="userId">The database ID of the profile to query.</param>
    /// <param name="score">The saved correct-answer score, when found.</param>
    /// <returns>True when a PRE_TEST score exists and was loaded.</returns>
    public bool TryGetPreTestScore(int userId, out int score)
    {
        score = 0;

        if (!IsDatabaseReady || userId <= 0)
        {
            Debug.LogWarning("Cannot load a PRE_TEST score without a ready database and valid profile ID.");
            return false;
        }

        try
        {
            int savedScore = db.ExecuteScalar<int>(@"
                SELECT COALESCE(
                    (
                        SELECT score
                        FROM assessments
                        WHERE user_id = ? AND assessment_type = 'PRE_TEST'
                        ORDER BY assessment_date DESC, assessment_id DESC
                        LIMIT 1
                    ),
                    -1
                );
            ", userId);

            if (savedScore < 0)
            {
                return false;
            }

            score = savedScore;
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load PRE_TEST score for profile " + userId + ":\n" + ex);
            return false;
        }
    }








    public bool HasCompletedScenario(int userId, string scenarioId)
    {
        int mappedScenarioId;
        if (!IsDatabaseReady || userId <= 0 || !TryMapScenarioId(scenarioId, out mappedScenarioId))
        {
            return false;
        }
        try
        {
            return db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM scenario_completions WHERE user_id = ? AND scenario_id = ?;",
                userId, mappedScenarioId) > 0;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to check scenario completion for profile " + userId + ":\n" + ex);
            return false;
        }
    }

    /// <summary>Persists the completed state for the current profile run.</summary>
    public bool MarkScenarioCompleted(int userId, string scenarioId)
    {
        int mappedScenarioId;
        int runId = CurrentRunId;
        if (!IsDatabaseReady || userId <= 0 || !IsCurrentProfileRun(userId, runId) ||
            !TryMapScenarioId(scenarioId, out mappedScenarioId))
        {
            return false;
        }
        try
        {
            db.RunInTransaction(() =>
            {
                if (!CanWriteForActiveProfile(userId, runId))
                {
                    throw new InvalidOperationException("Scenario completion requires the current profile run.");
                }
                db.Execute(@"
                    INSERT OR IGNORE INTO scenario_completions (user_id, scenario_id, completed_at)
                    VALUES (?, ?, ?);
                ", userId, mappedScenarioId, DateTime.UtcNow.ToString("o"));
            });
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to mark scenario complete for profile " + userId + ":\n" + ex);
            return false;
        }
    }

    /// <summary>
    /// Persists one scenario result and its profile state atomically. Score is only applied when the action is newly inserted.
    /// </summary>
    public bool CommitScenarioObjectiveCompletion(
        int userId,
        int runId,
        string scenarioId,
        string playerAction,
        bool isCorrect,
        double responseTimeSeconds,
        int scoreDelta,
        string checkpointId,
        float progressPercent)
    {
        int mappedScenarioId;
        if (!IsDatabaseReady || db == null || userId <= 0 || runId <= 0 ||
            !TryMapScenarioId(scenarioId, out mappedScenarioId) ||
            string.IsNullOrWhiteSpace(playerAction) || string.IsNullOrWhiteSpace(checkpointId) ||
            double.IsNaN(responseTimeSeconds) || double.IsInfinity(responseTimeSeconds) || responseTimeSeconds < 0d ||
            float.IsNaN(progressPercent) || float.IsInfinity(progressPercent))
        {
            Debug.LogWarning("Scenario completion data is invalid or has an unmapped stable scenario ID.");
            return false;
        }
        playerAction = playerAction.Trim();
        checkpointId = checkpointId.Trim();
        progressPercent = Mathf.Clamp(progressPercent, 0f, 100f);
        string now = DateTime.UtcNow.ToString("o");
        try
        {
            db.RunInTransaction(() =>
            {
                if (!IsCurrentProfileRun(userId, runId))
                {
                    throw new InvalidOperationException("Scenario completion requires the matching current profile run.");
                }
                int insertedActionRows = db.Execute(@"
                    INSERT OR IGNORE INTO scenario_actions
                        (user_id, scenario_id, player_action, is_correct, response_time)
                    VALUES (?, ?, ?, ?, ?);
                ", userId, mappedScenarioId, playerAction, isCorrect ? 1 : 0, responseTimeSeconds);
                int progressRows = db.Execute(@"
                    UPDATE progress
                    SET score = score + ?, checkpoint = ?,
                        progress_percent = MAX(progress_percent, ?), last_played = ?
                    WHERE user_id = ?;
                ", insertedActionRows == 1 ? scoreDelta : 0, checkpointId, progressPercent, now, userId);
                if (progressRows != 1)
                {
                    throw new InvalidOperationException("Scenario result has no profile progress row.");
                }
                db.Execute(@"
                    INSERT OR IGNORE INTO scenario_completions (user_id, scenario_id, completed_at)
                    VALUES (?, ?, ?);
                ", userId, mappedScenarioId, now);
            });
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to commit scenario '" + scenarioId + "' for profile " + userId + ":\n" + ex);
            return false;
        }
    }

    /// <summary>Returns persisted action results with their fixed catalog labels.</summary>
    public List<ScenarioResultSummary> GetScenarioResultSummaries(int userId)
    {
        if (!IsDatabaseReady || userId <= 0)
        {
            return new List<ScenarioResultSummary>();
        }
        try
        {
            return db.Query<ScenarioResultSummary>(@"
                SELECT s.scenario_id, s.scenario_name, s.scenario_type,
                       a.player_action, a.is_correct, a.response_time
                FROM scenario_actions a
                INNER JOIN scenarios s ON s.scenario_id = a.scenario_id
                WHERE a.user_id = ?
                ORDER BY s.scenario_id ASC;
            ", userId);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load scenario results for profile " + userId + ":\n" + ex);
            return new List<ScenarioResultSummary>();
        }
    }

    private bool CanWriteForActiveProfile(int userId, int runId)
    {
        return IsDatabaseReady && db != null && IsCurrentProfileRun(userId, runId) &&
               db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE user_id = ? AND status = 1;", userId) == 1;
    }


    /// <summary>Persists the PRE_TEST score and associated profile checkpoint.</summary>
    public bool SavePreTest(int userId, int score, float progressPercent)
    {
        int runId = CurrentRunId;
        if (!IsDatabaseReady || db == null || userId <= 0 || score < 0 || score > PreTestQuestionCount ||
            float.IsNaN(progressPercent) || float.IsInfinity(progressPercent) || runId <= 0)
        {
            Debug.LogError("A ready database, valid profile, PRE_TEST score, and finite progress value are required.");
            return false;
        }
        progressPercent = Mathf.Clamp(progressPercent, 0f, 100f);
        string now = DateTime.UtcNow.ToString("o");
        try
        {
            db.RunInTransaction(() =>
            {
                if (!CanWriteForActiveProfile(userId, runId))
                {
                    throw new InvalidOperationException("PRE_TEST writes require the current profile run.");
                }
                int completedAssessmentCount = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM assessments WHERE user_id = ? AND assessment_type = 'PRE_TEST';", userId);
                if (completedAssessmentCount > 0)
                {
                    throw new InvalidOperationException("This user has already completed the pre-test.");
                }
                db.Execute(@"
                    INSERT INTO assessments (user_id, assessment_type, score, assessment_date)
                    VALUES (?, 'PRE_TEST', ?, ?);
                ", userId, score, now);
                int progressRows = db.Execute(@"
                    UPDATE progress
                    SET checkpoint = 'quickcheck-pretest',
                        progress_percent = MAX(progress_percent, ?),
                        last_played = ?
                    WHERE user_id = ?;
                ", progressPercent, now, userId);
                if (progressRows != 1)
                {
                    throw new InvalidOperationException("PRE_TEST checkpoint could not be attached to the profile.");
                }
            });
            if (!ClearPreTestDraftPreferences(userId))
            {
                Debug.LogError("The pre-test was saved, but temporary answers could not be cleared for profile " + userId + ".");
            }
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save pre-test:\n" + ex);
            return false;
        }
    }


    /// <summary>
    public List<PreTestDraftAnswerRecord> GetPreTestDraftAnswers(int userId)
    {
        List<PreTestDraftAnswerRecord> savedAnswers = new List<PreTestDraftAnswerRecord>();
        if (!IsDatabaseReady || userId <= 0)
        {
            return savedAnswers;
        }

        try
        {
            if (HasCompletedPreTest(userId))
            {
                return savedAnswers;
            }

            for (int questionNumber = 1; questionNumber <= PreTestQuestionCount; questionNumber++)
            {
                string questionId = "Q" + questionNumber.ToString("00");
                string preferenceKey = CreatePreTestDraftPreferenceKey(userId, questionId);
                if (!PlayerPrefs.HasKey(preferenceKey))
                {
                    continue;
                }

                int selectedOptionIndex = PlayerPrefs.GetInt(preferenceKey, -1);
                if (selectedOptionIndex < 0 || selectedOptionIndex >= 4)
                {
                    Debug.LogWarning(
                        "Ignoring invalid saved pre-test option for profile " + userId +
                        " question " + questionId + "."
                    );
                    continue;
                }

                savedAnswers.Add(new PreTestDraftAnswerRecord
                {
                    question_id = questionId,
                    selected_option = GetPreTestOptionLetter(selectedOptionIndex)
                });
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load pre-test draft from PlayerPrefs:\n" + ex);
            return new List<PreTestDraftAnswerRecord>();
        }

        return savedAnswers;
    }

    /// <summary>
    /// Saves or updates one selected answer in the current profile's unfinished pre-test draft.
    /// </summary>
    public bool SavePreTestDraftAnswer(
        int userId,
        string questionId,
        string selectedOption)
    {
        if (!IsDatabaseReady || db == null || userId <= 0)
        {
            Debug.LogError("A ready database and valid user ID are required to save a pre-test draft.");
            return false;
        }

        string normalizedQuestionId;
        if (!TryNormalizePreTestQuestionId(questionId, out normalizedQuestionId, out _))
        {
            Debug.LogError("Question ID must be from Q01 through Q10.");
            return false;
        }

        int selectedOptionIndex;
        if (!TryGetPreTestOptionIndex(selectedOption, out selectedOptionIndex))
        {
            Debug.LogError("The selected option must be A, B, C, or D.");
            return false;
        }

        int runId = CurrentRunId;
        try
        {
            if (!CanWriteForActiveProfile(userId, runId))
            {
                Debug.LogError("Pre-test drafts can only be saved for the current profile run.");
                return false;
            }

            int userCount = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM users WHERE user_id = ?;",
                userId
            );
            if (userCount != 1)
            {
                Debug.LogError("Cannot save a draft for a nonexistent profile.");
                return false;
            }

            int completedCount = db.ExecuteScalar<int>(@"
                SELECT COUNT(*)
                FROM assessments
                WHERE user_id = ? AND assessment_type = 'PRE_TEST';
            ", userId);
            if (completedCount > 0)
            {
                ClearPreTestDraftPreferences(userId);
                Debug.LogError("This profile has already completed the pre-test.");
                return false;
            }

            string preferenceKey = CreatePreTestDraftPreferenceKey(userId, normalizedQuestionId);
            PlayerPrefs.SetInt(preferenceKey, selectedOptionIndex);
            PlayerPrefs.Save();
            if (!PlayerPrefs.HasKey(preferenceKey) || PlayerPrefs.GetInt(preferenceKey, -1) != selectedOptionIndex)
            {
                Debug.LogError(
                    "PlayerPrefs did not persist the answer for profile " + userId +
                    " question " + normalizedQuestionId + "."
                );
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save pre-test draft answer to PlayerPrefs:\n" + ex);
            return false;
        }
    }

    private static string CreatePreTestDraftPreferenceKey(int userId, string questionId)
    {
        return AssessmentDraftPreferencePrefix + userId + "." + questionId;
    }

    private static bool TryNormalizePreTestQuestionId(
        string questionId,
        out string normalizedQuestionId,
        out int questionNumber)
    {
        normalizedQuestionId = null;
        questionNumber = 0;
        if (string.IsNullOrWhiteSpace(questionId))
        {
            return false;
        }

        string normalized = questionId.Trim().ToUpperInvariant();
        if (normalized.Length != 3 || normalized[0] != 'Q' ||
            !int.TryParse(normalized.Substring(1), out questionNumber) ||
            questionNumber < 1 || questionNumber > PreTestQuestionCount)
        {
            return false;
        }

        normalizedQuestionId = "Q" + questionNumber.ToString("00");
        return true;
    }

    private static bool TryGetPreTestOptionIndex(string selectedOption, out int optionIndex)
    {
        optionIndex = -1;
        if (string.IsNullOrWhiteSpace(selectedOption))
        {
            return false;
        }

        switch (selectedOption.Trim().ToUpperInvariant())
        {
            case "A":
                optionIndex = 0;
                return true;
            case "B":
                optionIndex = 1;
                return true;
            case "C":
                optionIndex = 2;
                return true;
            case "D":
                optionIndex = 3;
                return true;
            default:
                return false;
        }
    }

    private static string GetPreTestOptionLetter(int optionIndex)
    {
        return optionIndex >= 0 && optionIndex < 4
            ? ((char)('A' + optionIndex)).ToString()
            : string.Empty;
    }

    private static bool ClearPreTestDraftPreferences(int userId)
    {
        if (userId <= 0)
        {
            return false;
        }

        try
        {
            for (int questionNumber = 1; questionNumber <= PreTestQuestionCount; questionNumber++)
            {
                string questionId = "Q" + questionNumber.ToString("00");
                PlayerPrefs.DeleteKey(CreatePreTestDraftPreferenceKey(userId, questionId));
            }

            PlayerPrefs.Save();
            for (int questionNumber = 1; questionNumber <= PreTestQuestionCount; questionNumber++)
            {
                string questionId = "Q" + questionNumber.ToString("00");
                string preferenceKey = CreatePreTestDraftPreferenceKey(userId, questionId);
                if (PlayerPrefs.HasKey(preferenceKey))
                {
                    Debug.LogError(
                        "Could not clear temporary pre-test answer " + preferenceKey + "."
                    );
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to clear profile " + userId + " pre-test draft preferences:\n" + ex);
            return false;
        }
    }

    /// <summary>Returns whether the profile has a persisted POST_TEST result.</summary>
    /// <param name="userId">The database ID of the profile to query.</param>
    /// <returns>True when a POST_TEST assessment exists; otherwise, false.</returns>
    public bool HasCompletedPostTest(int userId)
    {
        if (!IsDatabaseReady || db == null || userId <= 0) return false;
        try
        {
            return db.ExecuteScalar<int>(@"
                SELECT COUNT(*) FROM assessments
                WHERE user_id = ? AND assessment_type = 'POST_TEST';
            ", userId) > 0;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to check post-test completion:\n" + ex);
            return false;
        }
    }

    /// <summary>Persists a score and UTC date for the active profile's POST_TEST.</summary>
    /// <param name="userId">The active profile's database ID.</param>
    /// <param name="score">The correct-answer score, from zero through ten.</param>
    /// <returns>True when a new POST_TEST result was inserted; otherwise, false.</returns>
    public bool SavePostTest(int userId, int score)
    {
        int runId = CurrentRunId;
        if (!IsDatabaseReady || db == null || userId <= 0 || score < 0 || score > PostTestQuestionCount || runId <= 0)
        {
            Debug.LogError("A ready database, valid active profile, and POST_TEST score from 0 through 10 are required.");
            return false;
        }

        string utcDate = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        try
        {
            db.RunInTransaction(() =>
            {
                if (!CanWriteForActiveProfile(userId, runId))
                    throw new InvalidOperationException("POST_TEST writes require the current profile run.");

                int completedCount = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM assessments WHERE user_id = ? AND assessment_type = 'POST_TEST';", userId);
                if (completedCount > 0)
                    throw new InvalidOperationException("This profile has already completed the post-test.");

                db.Execute(@"
                    INSERT INTO assessments (user_id, assessment_type, score, assessment_date)
                    VALUES (?, 'POST_TEST', ?, ?);
                ", userId, score, utcDate);

                int progressRows = db.Execute(@"
                    UPDATE progress
                    SET checkpoint = ?, progress_percent = ?, last_played = ?
                    WHERE user_id = ?;
                ", PostTestCheckpointId, 100d, utcDate, userId);
                if (progressRows != 1)
                {
                    throw new InvalidOperationException("POST_TEST checkpoint could not be attached to the profile.");
                }
            });

            if (!ClearPostTestDraftPreferences(userId))
                Debug.LogError("The post-test was saved, but temporary post-test preferences could not be cleared for profile " + userId + ".");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save post-test:\n" + ex);
            return false;
        }
    }

    /// <summary>Loads test, decision, and progress results for a completed profile.</summary>
    /// <param name="userId">The database ID of the profile to query.</param>
    /// <param name="results">The loaded completion results, or null when they are unavailable.</param>
    /// <returns>True when the user, both tests, and a progress row exist and were read successfully.</returns>
    public bool TryGetGameCompletionResults(int userId, out GameCompletionResults results)
    {
        results = null;
        if (!IsDatabaseReady || db == null || userId <= 0) return false;

        try
        {
            List<GameCompletionResultsQueryRow> rows = db.Query<GameCompletionResultsQueryRow>(@"
                SELECT
                    (SELECT score FROM assessments
                     WHERE user_id = u.user_id AND assessment_type = 'PRE_TEST'
                     ORDER BY assessment_date DESC, assessment_id DESC LIMIT 1) AS pre_test_score,
                    (SELECT score FROM assessments
                     WHERE user_id = u.user_id AND assessment_type = 'POST_TEST'
                     ORDER BY assessment_date DESC, assessment_id DESC LIMIT 1) AS post_test_score,
                    COALESCE((SELECT SUM(is_correct) FROM scenario_actions WHERE user_id = u.user_id), 0) AS correct_decision_count,
                    (SELECT COUNT(*) FROM scenario_actions WHERE user_id = u.user_id) AS total_decision_count,
                    COALESCE((SELECT SUM(response_time) FROM scenario_actions WHERE user_id = u.user_id), 0) AS total_response_time_seconds,
                    COALESCE(p.progress_percent, 0) AS progress_percent,
                    COALESCE(p.play_time, 0) AS total_play_time_seconds
                FROM users u
                INNER JOIN progress p ON p.user_id = u.user_id
                WHERE u.user_id = ?
                    AND u.status = 1
                    AND EXISTS (SELECT 1 FROM assessments WHERE user_id = u.user_id AND assessment_type = 'PRE_TEST')
                    AND EXISTS (SELECT 1 FROM assessments WHERE user_id = u.user_id AND assessment_type = 'POST_TEST')
                LIMIT 1;
            ", userId);

            if (rows == null || rows.Count != 1) return false;

            GameCompletionResultsQueryRow row = rows[0];
            results = new GameCompletionResults
            {
                pre_test_score = row.pre_test_score,
                post_test_score = row.post_test_score,
                correct_decision_count = row.correct_decision_count,
                total_decision_count = row.total_decision_count,
                total_response_time_seconds = row.total_response_time_seconds,
                progress_percent = row.progress_percent,
                total_play_time_seconds = row.total_play_time_seconds
            };
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load game completion results for profile " + userId + ":\n" + ex);
            return false;
        }
    }

    /// <summary>Loads valid temporary POST_TEST answers in Q01-to-Q10 order.</summary>
    /// <param name="userId">The database ID of the profile to read.</param>
    /// <returns>The saved answers; invalid or missing entries are omitted.</returns>
    public List<PreTestDraftAnswerRecord> GetPostTestDraftAnswers(int userId)
    {
        List<PreTestDraftAnswerRecord> savedAnswers = new List<PreTestDraftAnswerRecord>();
        if (!IsDatabaseReady || db == null || userId <= 0) return savedAnswers;
        try
        {
            if (HasCompletedPostTest(userId))
            {
                ClearPostTestDraftPreferences(userId);
                return savedAnswers;
            }
            for (int questionNumber = 1; questionNumber <= PostTestQuestionCount; questionNumber++)
            {
                string questionId = "Q" + questionNumber.ToString("00", CultureInfo.InvariantCulture);
                string key = CreatePostTestAnswerPreferenceKey(userId, questionId);
                if (!PlayerPrefs.HasKey(key)) continue;
                int optionIndex;
                if (!TryGetPreTestOptionIndex(PlayerPrefs.GetString(key, string.Empty), out optionIndex))
                {
                    Debug.LogWarning("Ignoring invalid saved post-test option for profile " + userId + " question " + questionId + ".");
                    continue;
                }
                savedAnswers.Add(new PreTestDraftAnswerRecord
                {
                    question_id = questionId,
                    selected_option = GetPreTestOptionLetter(optionIndex)
                });
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load post-test draft from PlayerPrefs:\n" + ex);
            return new List<PreTestDraftAnswerRecord>();
        }
        return savedAnswers;
    }

    /// <summary>Saves one valid POST_TEST answer for the active profile run.</summary>
    /// <param name="userId">The active profile's database ID.</param>
    /// <param name="questionId">A question ID from Q01 through Q10.</param>
    /// <param name="selectedOption">The selected option, A through D.</param>
    /// <returns>True when the preference was saved and read back successfully.</returns>
    public bool SavePostTestDraftAnswer(int userId, string questionId, string selectedOption)
    {
        string normalizedQuestionId;
        if (!TryNormalizePostTestQuestionId(questionId, out normalizedQuestionId))
        {
            Debug.LogError("Post-test question ID must be from Q01 through Q10.");
            return false;
        }
        int optionIndex;
        if (!TryGetPreTestOptionIndex(selectedOption, out optionIndex))
        {
            Debug.LogError("The post-test selected option must be A, B, C, or D.");
            return false;
        }
        try
        {
            if (!CanSavePostTestDraft(userId)) return false;
            string option = GetPreTestOptionLetter(optionIndex);
            string key = CreatePostTestAnswerPreferenceKey(userId, normalizedQuestionId);
            PlayerPrefs.SetString(key, option);
            PlayerPrefs.Save();
            if (!PlayerPrefs.HasKey(key) || !string.Equals(PlayerPrefs.GetString(key, string.Empty), option, StringComparison.Ordinal))
            {
                Debug.LogError("PlayerPrefs did not persist the post-test answer for profile " + userId + " question " + normalizedQuestionId + ".");
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save post-test draft answer to PlayerPrefs:\n" + ex);
            return false;
        }
    }

    /// <summary>Returns whether this profile has a valid saved POST_TEST question permutation.</summary>
    public bool HasPostTestQuestionOrder(int userId)
    {
        if (!IsDatabaseReady || db == null || userId <= 0 || HasCompletedPostTest(userId)) return false;
        try
        {
            string key = CreatePostTestQuestionOrderPreferenceKey(userId);
            int[] order;
            return PlayerPrefs.HasKey(key) &&
                   TryParsePostTestOrder(PlayerPrefs.GetString(key, string.Empty), PostTestQuestionCount, out order);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to validate post-test question order from PlayerPrefs:\\n" + ex);
            return false;
        }
    }

    /// <summary>Returns whether this profile has a valid saved POST_TEST option permutation for a source question.</summary>
    public bool HasPostTestOptionOrder(int userId, int questionIndex)
    {
        if (!IsDatabaseReady || db == null || userId <= 0 || questionIndex < 0 ||
            questionIndex >= PostTestQuestionCount || HasCompletedPostTest(userId)) return false;
        try
        {
            string key = CreatePostTestOptionOrderPreferenceKey(userId, questionIndex);
            int[] order;
            return PlayerPrefs.HasKey(key) &&
                   TryParsePostTestOrder(PlayerPrefs.GetString(key, string.Empty), PostTestOptionCount, out order);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to validate post-test option order from PlayerPrefs:\\n" + ex);
            return false;
        }
    }


    /// <summary>Loads the saved POST_TEST question permutation, or natural order when none is valid.</summary>
    /// <param name="userId">The database ID of the profile to read.</param>
    /// <returns>A permutation of question indexes zero through nine.</returns>
    public int[] GetPostTestQuestionOrder(int userId)
    {
        int[] defaultOrder = CreateIdentityOrder(PostTestQuestionCount);
        if (!IsDatabaseReady || db == null || userId <= 0) return defaultOrder;
        try
        {
            if (HasCompletedPostTest(userId))
            {
                ClearPostTestDraftPreferences(userId);
                return defaultOrder;
            }
            string key = CreatePostTestQuestionOrderPreferenceKey(userId);
            if (!PlayerPrefs.HasKey(key)) return defaultOrder;
            int[] savedOrder;
            if (TryParsePostTestOrder(PlayerPrefs.GetString(key, string.Empty), PostTestQuestionCount, out savedOrder)) return savedOrder;
            Debug.LogWarning("Ignoring invalid saved post-test question order for profile " + userId + ".");
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load post-test question order from PlayerPrefs:\n" + ex);
        }
        return defaultOrder;
    }

    /// <summary>Saves a valid POST_TEST question permutation for the active profile run.</summary>
    /// <param name="userId">The active profile's database ID.</param>
    /// <param name="questionOrder">A permutation of question indexes zero through nine.</param>
    /// <returns>True when the permutation was saved and read back successfully.</returns>
    public bool SavePostTestQuestionOrder(int userId, int[] questionOrder)
    {
        if (!IsExactPermutation(questionOrder, PostTestQuestionCount))
        {
            Debug.LogError("Post-test question order must be a permutation of indexes 0 through 9.");
            return false;
        }
        try
        {
            if (!CanSavePostTestDraft(userId)) return false;
            string key = CreatePostTestQuestionOrderPreferenceKey(userId);
            PlayerPrefs.SetString(key, SerializePostTestOrder(questionOrder));
            PlayerPrefs.Save();
            int[] readBackOrder;
            return PlayerPrefs.HasKey(key) &&
                   TryParsePostTestOrder(PlayerPrefs.GetString(key, string.Empty), PostTestQuestionCount, out readBackOrder) &&
                   AreOrdersEqual(questionOrder, readBackOrder);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save post-test question order to PlayerPrefs:\n" + ex);
            return false;
        }
    }

    /// <summary>Loads the saved POST_TEST option permutation, or natural order when absent or invalid.</summary>
    /// <param name="userId">The database ID of the profile to read.</param>
    /// <param name="questionIndex">The zero-based question index, from zero through nine.</param>
    /// <returns>A permutation of option indexes zero through three.</returns>
    public int[] GetPostTestOptionOrder(int userId, int questionIndex)
    {
        int[] defaultOrder = CreateIdentityOrder(PostTestOptionCount);
        if (!IsDatabaseReady || db == null || userId <= 0 || questionIndex < 0 || questionIndex >= PostTestQuestionCount) return defaultOrder;
        try
        {
            if (HasCompletedPostTest(userId))
            {
                ClearPostTestDraftPreferences(userId);
                return defaultOrder;
            }
            string key = CreatePostTestOptionOrderPreferenceKey(userId, questionIndex);
            if (!PlayerPrefs.HasKey(key)) return defaultOrder;
            int[] savedOrder;
            if (TryParsePostTestOrder(PlayerPrefs.GetString(key, string.Empty), PostTestOptionCount, out savedOrder)) return savedOrder;
            Debug.LogWarning("Ignoring invalid saved post-test option order for profile " + userId + " question index " + questionIndex + ".");
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to load post-test option order from PlayerPrefs:\n" + ex);
        }
        return defaultOrder;
    }

    /// <summary>Saves a valid POST_TEST option permutation for a question and the active profile run.</summary>
    /// <param name="userId">The active profile's database ID.</param>
    /// <param name="questionIndex">The zero-based question index, from zero through nine.</param>
    /// <param name="optionOrder">A permutation of option indexes zero through three.</param>
    /// <returns>True when the permutation was saved and read back successfully.</returns>
    public bool SavePostTestOptionOrder(int userId, int questionIndex, int[] optionOrder)
    {
        if (questionIndex < 0 || questionIndex >= PostTestQuestionCount || !IsExactPermutation(optionOrder, PostTestOptionCount))
        {
            Debug.LogError("Post-test option order requires an index from 0 through 9 and a permutation of indexes 0 through 3.");
            return false;
        }
        try
        {
            if (!CanSavePostTestDraft(userId)) return false;
            string key = CreatePostTestOptionOrderPreferenceKey(userId, questionIndex);
            PlayerPrefs.SetString(key, SerializePostTestOrder(optionOrder));
            PlayerPrefs.Save();
            int[] readBackOrder;
            return PlayerPrefs.HasKey(key) &&
                   TryParsePostTestOrder(PlayerPrefs.GetString(key, string.Empty), PostTestOptionCount, out readBackOrder) &&
                   AreOrdersEqual(optionOrder, readBackOrder);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save post-test option order to PlayerPrefs:\n" + ex);
            return false;
        }
    }

    /// <summary>Deletes only the profile's versioned POST_TEST draft answers and shuffle maps.</summary>
    /// <param name="userId">The database ID of the profile to clear.</param>
    /// <returns>True when all POST_TEST temporary keys were removed and verified.</returns>
    public bool ClearPostTestDraftPreferences(int userId)
    {
        if (userId <= 0) return false;
        try
        {
            for (int questionNumber = 1; questionNumber <= PostTestQuestionCount; questionNumber++)
            {
                string questionId = "Q" + questionNumber.ToString("00", CultureInfo.InvariantCulture);
                PlayerPrefs.DeleteKey(CreatePostTestAnswerPreferenceKey(userId, questionId));
                PlayerPrefs.DeleteKey(CreatePostTestOptionOrderPreferenceKey(userId, questionNumber - 1));
            }
            PlayerPrefs.DeleteKey(CreatePostTestQuestionOrderPreferenceKey(userId));
            PlayerPrefs.Save();
            for (int questionNumber = 1; questionNumber <= PostTestQuestionCount; questionNumber++)
            {
                string questionId = "Q" + questionNumber.ToString("00", CultureInfo.InvariantCulture);
                if (PlayerPrefs.HasKey(CreatePostTestAnswerPreferenceKey(userId, questionId)) ||
                    PlayerPrefs.HasKey(CreatePostTestOptionOrderPreferenceKey(userId, questionNumber - 1)))
                {
                    Debug.LogError("Could not clear temporary post-test preferences for profile " + userId + ".");
                    return false;
                }
            }
            if (PlayerPrefs.HasKey(CreatePostTestQuestionOrderPreferenceKey(userId)))
            {
                Debug.LogError("Could not clear the temporary post-test question order for profile " + userId + ".");
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to clear profile " + userId + " post-test draft preferences:\n" + ex);
            return false;
        }
    }

    private bool CanSavePostTestDraft(int userId)
    {
        if (userId <= 0 || !CanWriteForActiveProfile(userId, CurrentRunId))
        {
            Debug.LogWarning("Post-test drafts can only be saved for the current profile run.");
            return false;
        }
        int completedCount = db.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM assessments WHERE user_id = ? AND assessment_type = 'POST_TEST';", userId);
        if (completedCount > 0)
        {
            ClearPostTestDraftPreferences(userId);
            Debug.LogWarning("This profile has already completed the post-test.");
            return false;
        }
        return true;
    }

    private static bool TryNormalizePostTestQuestionId(string questionId, out string normalizedQuestionId)
    {
        normalizedQuestionId = null;
        if (string.IsNullOrWhiteSpace(questionId)) return false;
        string normalized = questionId.Trim().ToUpperInvariant();
        int questionNumber;
        if (normalized.Length != 3 || normalized[0] != 'Q' ||
            !int.TryParse(normalized.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out questionNumber) ||
            questionNumber < 1 || questionNumber > PostTestQuestionCount) return false;
        normalizedQuestionId = "Q" + questionNumber.ToString("00", CultureInfo.InvariantCulture);
        return true;
    }

    private static string CreatePostTestAnswerPreferenceKey(int userId, string questionId)
    {
        return PostTestDraftPreferencePrefix + userId.ToString(CultureInfo.InvariantCulture) + ".Answer." + questionId;
    }

    private static string CreatePostTestQuestionOrderPreferenceKey(int userId)
    {
        return PostTestDraftPreferencePrefix + userId.ToString(CultureInfo.InvariantCulture) + ".QuestionOrder";
    }

    private static string CreatePostTestOptionOrderPreferenceKey(int userId, int questionIndex)
    {
        return PostTestDraftPreferencePrefix + userId.ToString(CultureInfo.InvariantCulture) + ".OptionOrder." +
               questionIndex.ToString(CultureInfo.InvariantCulture);
    }

    private static int[] CreateIdentityOrder(int count)
    {
        int[] order = new int[count];
        for (int index = 0; index < count; index++) order[index] = index;
        return order;
    }

    private static bool IsExactPermutation(int[] values, int expectedCount)
    {
        if (values == null || values.Length != expectedCount) return false;
        bool[] seen = new bool[expectedCount];
        for (int index = 0; index < values.Length; index++)
        {
            int value = values[index];
            if (value < 0 || value >= expectedCount || seen[value]) return false;
            seen[value] = true;
        }
        return true;
    }

    private static string SerializePostTestOrder(int[] order)
    {
        string[] serializedValues = new string[order.Length];
        for (int index = 0; index < order.Length; index++)
            serializedValues[index] = order[index].ToString(CultureInfo.InvariantCulture);
        return string.Join(",", serializedValues);
    }

    private static bool TryParsePostTestOrder(string serializedOrder, int expectedCount, out int[] order)
    {
        order = null;
        if (string.IsNullOrEmpty(serializedOrder)) return false;
        string[] serializedValues = serializedOrder.Split(',');
        if (serializedValues.Length != expectedCount) return false;
        int[] parsedOrder = new int[expectedCount];
        for (int index = 0; index < serializedValues.Length; index++)
        {
            if (!int.TryParse(serializedValues[index], NumberStyles.None, CultureInfo.InvariantCulture, out parsedOrder[index])) return false;
        }
        if (!IsExactPermutation(parsedOrder, expectedCount)) return false;
        order = parsedOrder;
        return true;
    }

    private static bool AreOrdersEqual(int[] first, int[] second)
    {
        if (first == null || second == null || first.Length != second.Length) return false;
        for (int index = 0; index < first.Length; index++)
            if (first[index] != second[index]) return false;
        return true;
    }



    private void BeginPlayTimeTracking()
    {
        pendingPlayTimeSeconds = 0d;
        playTimeSaveElapsedSeconds = 0f;
        isTrackingPlayTime = CurrentUserId > 0 && CurrentRunId > 0 && IsCurrentProfileRun(CurrentUserId, CurrentRunId);
    }

    /// <summary>Flushes play time and updates the active profile's last-played timestamp.</summary>
    public bool SaveCurrentSessionSnapshot()
    {
        int userId = CurrentUserId;
        int runId = CurrentRunId;
        if (!IsDatabaseReady || db == null || userId <= 0 || runId <= 0 ||
            !IsCurrentProfileRun(userId, runId))
        {
            return false;
        }
        double secondsToSave = Math.Max(0d, pendingPlayTimeSeconds);
        string now = DateTime.UtcNow.ToString("o");
        try
        {
            db.RunInTransaction(() =>
            {
                if (!CanWriteForActiveProfile(userId, runId))
                {
                    throw new InvalidOperationException("Profile snapshots require the current profile run.");
                }
                int progressRows = db.Execute(@"
                    UPDATE progress SET play_time = play_time + ?, last_played = ? WHERE user_id = ?;
                ", secondsToSave, now, userId);
                if (progressRows != 1)
                {
                    throw new InvalidOperationException("Snapshot could not be saved for the active profile.");
                }
            });
            pendingPlayTimeSeconds = Math.Max(0d, pendingPlayTimeSeconds - secondsToSave);
            playTimeSaveElapsedSeconds = 0f;
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save profile snapshot:\n" + ex);
            return false;
        }
    }

    private void FlushPlayTime()
    {
        int userId = CurrentUserId;
        int runId = CurrentRunId;
        if (!IsDatabaseReady || db == null || userId <= 0 || pendingPlayTimeSeconds <= 0d ||
            !IsCurrentProfileRun(userId, runId))
        {
            return;
        }
        double secondsToSave = pendingPlayTimeSeconds;
        string now = DateTime.UtcNow.ToString("o");
        try
        {
            int updatedRows = db.Execute(@"
                UPDATE progress SET play_time = play_time + ?, last_played = ? WHERE user_id = ?;
            ", secondsToSave, now, userId);
            if (updatedRows != 1)
            {
                throw new InvalidOperationException("No progress record exists for the active profile.");
            }
            pendingPlayTimeSeconds = Math.Max(0d, pendingPlayTimeSeconds - secondsToSave);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to save accumulated play time:\n" + ex);
        }
    }
    // =========================================================
    // DATABASE CLOSE
    // =========================================================

    private void CloseDatabase()
    {
        if (db != null)
        {
            db.Close();
            db = null;
        }
    }
}

internal class GameCompletionResultsQueryRow
{
    /// <summary>Creates a row for SQLite query materialization.</summary>
    public GameCompletionResultsQueryRow() { }

    public int pre_test_score { get; set; }
    public int post_test_score { get; set; }
    public int correct_decision_count { get; set; }
    public int total_decision_count { get; set; }
    public double total_response_time_seconds { get; set; }
    public double progress_percent { get; set; }
    public double total_play_time_seconds { get; set; }
}

[System.Serializable]
public class ObjectiveNotificationProfileRecord
{
    public int user_id { get; set; }
}

[System.Serializable]
public class ObjectiveNotificationStateMigrationRecord
{
    public int user_id { get; set; }
    public string objective_id { get; set; }
    public int seen { get; set; }
    public int sound_played { get; set; }
    public int announced { get; set; }
}

[System.Serializable]
public class LegacyScenarioActionMigrationRecord
{
    public int action_id { get; set; }
    public int user_id { get; set; }
    public string scenario_id { get; set; }
    public string action_name { get; set; }
    public string outcome_name { get; set; }
    public int outcome_value { get; set; }
    public int response_time_ms { get; set; }
    public double response_seconds { get; set; }
    public string action_at { get; set; }
    public int session_id { get; set; }
    public int sequence_number { get; set; }
    public bool is_current_shape { get; set; }
}

[System.Serializable]
public class LegacyScenarioCompletionMigrationRecord
{
    public int completion_id { get; set; }
    public int user_id { get; set; }
    public string scenario_id { get; set; }
    public string completed_at { get; set; }
}

[System.Serializable]
public class LegacyScenarioEmailReadMigrationRecord
{
    public int user_id { get; set; }
    public string scenario_id { get; set; }
    public int is_read { get; set; }
}

[System.Serializable]
public class LegacyProgressSessionMigrationRecord
{
    public int user_id { get; set; }
    public int current_session_id { get; set; }
}

[System.Serializable]
public class LegacyProgressMigrationRecord
{
    public int progress_id { get; set; }
    public int user_id { get; set; }
    public string checkpoint { get; set; }
    public int score { get; set; }
    public string last_played { get; set; }
    public double progress_percent { get; set; }
    public double play_time { get; set; }
}

[System.Serializable]
public class ScenarioCatalogSourceMigrationRecord
{
    public string scenario_id { get; set; }
    public string scenario_name { get; set; }
    public string scenario_type { get; set; }
}

[System.Serializable]
public class ScenarioCatalogMigrationRecord
{
    public int scenario_id { get; set; }
    public string scenario_name { get; set; }
    public string scenario_type { get; set; }
}

[System.Serializable]
public class ScenarioResultSummary
{
    public int scenario_id { get; set; }
    public string scenario_name { get; set; }
    public string scenario_type { get; set; }
    public string player_action { get; set; }
    public int is_correct { get; set; }
    public double response_time { get; set; }
}

[System.Serializable]
public class ScenarioActionPreservationRecord
{
    public int action_id { get; set; }
    public int user_id { get; set; }
    public int scenario_id { get; set; }
    public string player_action { get; set; }
    public int is_correct { get; set; }
    public double response_time { get; set; }
}

[System.Serializable]
public class ScenarioCompletionPreservationRecord
{
    public int completion_id { get; set; }
    public int user_id { get; set; }
    public int scenario_id { get; set; }
    public string completed_at { get; set; }
}

[System.Serializable]
public class TableColumn
{
    public int cid { get; set; }
    public string name { get; set; }
    public string type { get; set; }
    public int notnull { get; set; }
    public string dflt_value { get; set; }
    public int pk { get; set; }
}

[System.Serializable]
public class DatabaseProfileSummary
{
    public int user_id { get; set; }
    public string nickname { get; set; }
    public string last_played { get; set; }
    public string checkpoint { get; set; }
    public double progress_percent { get; set; }
    public double play_time { get; set; }
}

[System.Serializable]
public class ForeignKeyDefinition
{
    public int id { get; set; }
    public int seq { get; set; }
    public string table { get; set; }
    public string from { get; set; }
    public string to { get; set; }
    public string on_update { get; set; }
    public string on_delete { get; set; }
    public string match { get; set; }
}


[System.Serializable]
public class DatabaseUser
{
    public int user_id { get; set; }

    public string nickname { get; set; }

    public string created_at { get; set; }

    public int slot_no { get; set; }

    public int status { get; set; }
}


[System.Serializable]
public class SqliteWalCheckpointResult
{
    public int busy { get; set; }
    public int log { get; set; }
    public int checkpointed { get; set; }
}

[System.Serializable]
public class UserMigrationSnapshot
{
    public int user_id { get; set; }
    public string nickname { get; set; }
    public string created_at { get; set; }
    public int? slot_value { get; set; }
    public int status_value { get; set; }
    public int desktop_tutorial_completed_value { get; set; }
    public int intro_cutscene_completed_value { get; set; }
    public int pre_test_fresh_start_reset_v1_value { get; set; }
    public int post_tutorial_save_toast_shown_value { get; set; }
    public int desktop_tutorial_save_toast_shown_value { get; set; }
}

public sealed class GameStateMigrationDefinition
{
    public string LegacyColumnName { get; private set; }
    public string StateName { get; private set; }
    public string SnapshotValueAlias { get; private set; }

    public GameStateMigrationDefinition(string legacyColumnName, string stateName)
    {
        LegacyColumnName = legacyColumnName;
        StateName = stateName;
        SnapshotValueAlias = legacyColumnName + "_value";
    }
}

[System.Serializable]
public class SqliteTableName
{
    public string name { get; set; }
}

[System.Serializable]
public class ForeignKeyCheckRecord
{
    public string table { get; set; }
    public long? rowid { get; set; }
    public string parent { get; set; }
    public int fkid { get; set; }
}

[System.Serializable]
public class ProfileUserId
{
    public int user_id { get; set; }
}

[System.Serializable]
public class AssessmentMigrationRecord
{
    public int assessment_id { get; set; }
    public int user_id { get; set; }
    public string assessment_type { get; set; }
    public int score { get; set; }
    public string assessment_date { get; set; }
}

[System.Serializable]
public class LegacyAssessmentSourceRecord
{
    public int assessment_id { get; set; }
    public int user_id { get; set; }
    public string assessment_type { get; set; }
    public int score { get; set; }
    public string assessment_date { get; set; }
    public int? attempt_no { get; set; }
    public int? total_questions { get; set; }
}

[System.Serializable]
public class AssessmentTableDefinition
{
    public string sql { get; set; }
}

[System.Serializable]
public class UserIndexDefinition
{
    public string name { get; set; }
    public int unique { get; set; }
    public string origin { get; set; }
    public int partial { get; set; }
}

[System.Serializable]
public class LegacyPreTestDraftRecord
{
    public int user_id { get; set; }
    public string question_id { get; set; }
    public string selected_option { get; set; }
}

[System.Serializable]
public class PreTestDraftMigrationRecord
{
    public int user_id { get; set; }
    public string question_id { get; set; }
    public int selected_option { get; set; }
}

[System.Serializable]
public class PreTestDraftAnswerRecord
{
    public string question_id { get; set; }
    public string selected_option { get; set; }
}
