namespace projekt_zespolowy.ViewModels
{
    public class UserBalanceViewModel
    {
        public string UserId { get; set; }
        public string Email { get; set; }
        public decimal TotalIncome { get; set; }
        public decimal TotalExpense { get; set; }
        public decimal Balance => TotalIncome - TotalExpense;
    }
}