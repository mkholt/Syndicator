namespace Syndicator.Data.Auth
{
    public interface IUserOwned
    {
        //This holds the UserId of the person who created it
        string OwnedBy { get; }

        //This the method to set it
        void SetOwnedBy(string protectKey);
    }
}
