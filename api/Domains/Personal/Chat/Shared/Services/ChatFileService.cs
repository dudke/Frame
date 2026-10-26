using API.Domains.Personal.Chat.Repositories;
namespace API.Domains.Personal.Chat.Services;
public sealed class ChatFileService(ChatFileRepository files){
 public Task<API.Domains.Personal.Chat.Entities.ChatAttachment> Upload(long id,IFormFile file,string requestId,CancellationToken token)=>files.Upload(id,file,requestId,token);
 public Task<(Stream Stream,API.Domains.Personal.Chat.Entities.ChatAttachment File)> Download(long conversationId,long id)=>files.Download(conversationId,id);
}
