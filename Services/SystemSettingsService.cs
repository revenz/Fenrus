using Fenrus.Controllers;
using Fenrus.Models;

namespace Fenrus.Services;

/// <summary>
/// Service for system settings
/// </summary>
public class SystemSettingsService
{
    private static SystemSettings Settings;
    private static readonly string Filename = Path.Combine(DirectoryHelper.GetDataDirectory(), "system.json");
    /// <summary>
    /// Gets if init configuration is done
    /// </summary>
    public static bool InitConfigDone { get; private set; }

    /// <summary>
    /// Gets if using OAuth
    /// </summary>
    public static bool UsingOAuth => EnvironmentOidc != null || Settings?.Strategy == AuthStrategy.OAuthStrategy;

    /// <summary>
    /// Gets the OpenID Connect provider set in the environment (OidcAuthority, OidcClientId and OidcClientSecret, eg by
    /// a server like Fortilla that signs its users in), null when they are not all set. Set, it signs in with it whatever
    /// the settings say, and the initial configuration is skipped (the first user to sign in is the admin)
    /// </summary>
    public static (string Authority, string ClientId, string Secret)? EnvironmentOidc
    {
        get
        {
            string? Env(string name) => Environment.GetEnvironmentVariable(name)?.Trim().Trim('"') is { Length: > 0 } value ? value : null;
            return Env("OidcAuthority") is { } authority && Env("OidcClientId") is { } clientId && Env("OidcClientSecret") is { } secret
                ? (authority, clientId, secret)
                : null;
        }
    }

    static SystemSettingsService()
    {
        InitConfigDone = GetInitConfigDone();
        
        SystemSettings settings;
        if (InitConfigDone)
        {
            settings = Load();
            if (settings != null)
            {
                Settings = settings;
                return;
            }
        }

        // doesnt exist, or corrupt, lets create a new file
        settings = new();
        settings.AllowGuest = true;
        settings.AllowRegister = true;
        Settings = settings;
        SaveSettings();
        // signed in by a provider set in the environment there is nothing to set up first
        InitConfigDone = EnvironmentOidc != null;
    }

    private static void SaveSettings()
    {
        var existing = DbHelper.FirstOrDefault<SystemSettings>();
        if(existing == null)
            DbHelper.InsertBasic(Settings);
        else
            DbHelper.Update(Settings);
        if (InitConfigDone == false)
            InitConfigDone = GetInitConfigDone();
    }

    private static SystemSettings? Load()
        => DbHelper.FirstOrDefault<SystemSettings>();

    /// <summary>
    /// Gets the system settings
    /// </summary>
    /// <returns>the system settings</returns>
    public SystemSettings Get()
        => Settings;

    /// <summary>
    /// Saves the current system settings
    /// </summary>
    public void Save()
        => SaveSettings();

    /// <summary>
    /// Gets if initial configuration is done
    /// </summary>
    /// <returns>if initial configuration is done</returns>
    private static bool GetInitConfigDone()
    {
        if (File.Exists(DbHelper.DbFile) == false)
        {
            Logger.ILog("GetInitConfigDone(): DbFile Does not exist: " + DbHelper.DbFile);
            return false;
        }

        var settings = DbHelper.FirstOrDefault<SystemSettings>();
        if (settings == null)
        {
            Logger.ILog("GetInitConfigDone(): SystemSettings not saved in database");
            return false;
        }

        // signed in by a provider set in the environment: the first user to sign in is the admin
        if (EnvironmentOidc != null)
        {
            Logger.ILog("GetInitConfigDone(): Using OpenID Connect from the environment");
            return true;
        }

        // look for an admin user
        using var db = DbHelper.GetDb();
        var collection = db.GetCollection<Models.User>();
        collection.EnsureIndex(x => x.IsAdmin);
        var admins = collection.Query().Where(x => x.IsAdmin).Count();
        bool hasAdmins = admins > 0;
        if (hasAdmins)
            return true;
        
        // check if they are using SSO, if they are and theres no admins, we say initial config is done so they
        // can register the admin
        if (settings.Strategy == AuthStrategy.OAuthStrategy)
        {
            Logger.ILog("GetInitConfigDone(): No Admins but using OAuth");
            return true;
        }

        Logger.ILog("GetInitConfigDone(): No Admins in database and using Strategy: " + settings.Strategy);
        return false;
    }

    /// <summary>
    /// Marks the initial configuration as done
    /// </summary>
    public void MarkInitConfigDone()
        => InitConfigDone = true;

    /// <summary>
    /// Deletes the system configuration from the database.
    /// Use this to reset initial configuration
    /// </summary>
    public void Delete()
    {
        using var db = DbHelper.GetDb();
        var collection = db.GetCollection<SystemSettings>(nameof(SystemSettings));
        collection.DeleteAll();
        InitConfigDone = false;
    }

    /// <summary>
    /// Saves the available options from the UI editor
    /// </summary>
    /// <param name="model">the UI system settings model</param>
    public void SaveFromEditor(SystemSettings model)
    {
        var existing = Get();
        existing.SmtpServer = model.SmtpServer;
        existing.SmtpPort = model.SmtpPort;
        existing.SmtpUser = model.SmtpUser;
        existing.SmtpPasswordEncrypted = model.SmtpPasswordEncrypted;
        existing.SmtpSender = model.SmtpSender;
        DbHelper.Update(existing);
    }
}