using API.Domains.Personal.Chat.Repositories;
namespace API.Domains.Personal.Chat.Services;
/// <summary>聊天附件业务服务</summary>
/// <param name="files">附件服务。</param>
public sealed class ChatFileService(ChatFileRepository files){
 /// <summary>聊天附件：保存已校验的上传附件。</summary>
 /// <param name="id">标识。</param>
 /// <param name="file">上传文件。</param>
 /// <param name="requestId">幂等请求标识。</param>
 /// <param name="token">取消令牌。</param>
 /// <returns>操作结果。</returns>
 public Task<API.Domains.Personal.Chat.Entities.ChatAttachment> Upload(long id,IFormFile file,string requestId,CancellationToken token)=>files.Upload(id,file,requestId,token);
 /// <summary>聊天附件：读取有权访问的附件。</summary>
 /// <param name="conversationId">会话标识。</param>
 /// <param name="id">标识。</param>
 /// <returns>操作结果。</returns>
 public Task<(Stream Stream,API.Domains.Personal.Chat.Entities.ChatAttachment File)> Download(long conversationId,long id)=>files.Download(conversationId,id);
}
