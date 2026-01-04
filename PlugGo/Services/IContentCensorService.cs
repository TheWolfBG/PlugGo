using System.Threading.Tasks;

namespace PlugGo.Services
{
    public interface IContentCensorService
    {
        /// <summary>
        /// Връща plain text с цензура (****) според активните правила.
        /// </summary>
        Task<string> CensorAsync(string? text);

        /// <summary>
        /// Връща безопасен HTML за публичен изглед (цензура + encode + <br/>).
        /// </summary>
        Task<string> RenderPublicHtmlAsync(string? text);

        /// <summary>
        /// Връща безопасен HTML за модератори (оригинал, но забранените думи са оцветени).
        /// </summary>
        Task<string> RenderPrivilegedHtmlAsync(string? text);
    }
}
