using API.Domains.Personal.Chat.Entities;
using API.Domains.Personal.Repositories;
using API.Infrastructure;
using API.Tools.Common;
namespace API.Domains.Personal.Chat.Repositories;
// 聊天附件使用独立私有目录 下载始终校验会话参与关系
/// <summary>聊天附件数据访问</summary>
/// <param name="chat">聊天数据仓储。</param>
/// <param name="environment">宿主运行环境。</param>
/// <param name="configuration">应用配置。</param>
/// <param name="limits">运行限制配置。</param>
public sealed class ChatFileRepository(ChatRepository chat,IWebHostEnvironment environment,IConfiguration configuration,FrameworkOptions limits)
{
    private AccountFeatureRepository Store=>chat.Store;
    private string Root=>Path.GetFullPath(configuration["Infrastructure:Storage:LocalRoot"]??"storage",environment.ContentRootPath);
    private string Resolve(string key){
        if(!System.Text.RegularExpressions.Regex.IsMatch(key,@"^personal/chat/[a-f0-9]{32}$")) throw new BusinessException("文件标识无效");
        var path=Path.GetFullPath(Path.Combine(Root,key));
        for(var directory=new DirectoryInfo(Path.GetDirectoryName(path)!);directory!=null;directory=directory.Parent){if(directory.Exists&&directory.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new BusinessException("不支持链接目录");if(directory.FullName.Equals(Root,StringComparison.OrdinalIgnoreCase))break;}
        if(File.Exists(path)&&File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new BusinessException("文件标识无效");
        return path;
    }
    /// <summary>聊天附件：保存已校验的上传附件。</summary>
    /// <param name="id">标识。</param>
    /// <param name="file">上传文件。</param>
    /// <param name="requestId">幂等请求标识。</param>
    /// <param name="token">取消令牌。</param>
    /// <returns>操作结果。</returns>
    public async Task<ChatAttachment> Upload(long id,IFormFile file,string requestId,CancellationToken token){
        await chat.Participant(id);
        var (conversation,_)=await chat.Participant(id);
        await chat.RequireContact(conversation.LowUserId==Store.Actor?conversation.HighUserId:conversation.LowUserId);
        if(!Guid.TryParse(requestId,out var request))throw new BusinessException("提交标识无效");
        var key=request.ToString("N");
        var old=await Store.Own<ChatAttachment>().Where(x=>x.RequestId==key).FirstAsync();
        if(old!=null){if(old.ConversationId!=id||old.Length!=file.Length||old.FileName!=Path.GetFileName(file.FileName))throw new BusinessException("提交标识已用于其他操作");return old;}
        if(file.Length<=0||file.Length>limits.MaxUploadBytes)throw new BusinessException("文件超过上传大小限制");
        var name=Path.GetFileName(file.FileName);if(name.Length==0||name.Length>250||name.Any(char.IsControl))throw new BusinessException("文件名称无效");
        var storage="personal/chat/"+Guid.NewGuid().ToString("N");var path=Resolve(storage);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try{
            long length;
            await using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            await using(var input=file.OpenReadStream()){length=await StorageCopy.CopyAsync(input,output,limits.MaxUploadBytes,token);}
            var extension=Path.GetExtension(name).ToLowerInvariant();
            var type=extension switch{".png"=>"image/png",".jpg" or ".jpeg"=>"image/jpeg",".gif"=>"image/gif",".webp"=>"image/webp",".mp3"=>"audio/mpeg",".wav"=>"audio/wav",_=>"application/octet-stream"};
            if(type.StartsWith("image/")){try{if(!ImageFiles.CanPreview(path,token))type="application/octet-stream";}catch(OperationCanceledException){throw;}catch{type="application/octet-stream";}}
            return await Store.Transaction("chat-v1:write",async()=>{await chat.Participant(id);await chat.RequireContact(conversation.LowUserId==Store.Actor?conversation.HighUserId:conversation.LowUserId);var row=new ChatAttachment{OwnerUserId=Store.Actor,ConversationId=id,RequestId=key,FileName=name,StorageKey=storage,Length=length,ContentType=type};await Store.Insert(row);return row;});
        }catch{File.Delete(path);throw;}
    }
    /// <summary>聊天附件：读取有权访问的附件。</summary>
    /// <param name="conversationId">会话标识。</param>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<(Stream Stream,ChatAttachment File)> Download(long conversationId,long id){
        var (_, member) = await chat.Participant(conversationId);
        var row=await Store.Db.Queryable<ChatAttachment>().Where(x=>x.Id==id&&x.ConversationId==conversationId&&!x.IsDeleted).FirstAsync()??throw new BusinessException("文件不存在",HttpStatusCode.NotFound);
        if(row.MessageId==null&&row.OwnerUserId!=Store.Actor)throw new BusinessException("文件不存在",HttpStatusCode.NotFound);
        if (row.MessageId is long messageId && !await Store.Db.Queryable<ChatMessage>().Where(x => x.Id == messageId && !x.IsDeleted && x.ConversationId == conversationId && x.Sequence > member.ClearedSequence).AnyAsync()) throw new BusinessException("文件不存在",HttpStatusCode.NotFound);
        var path=Resolve(row.StorageKey);if(!File.Exists(path))throw new BusinessException("文件不存在",HttpStatusCode.NotFound);
        return(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true),row);
    }
}
