import { useQuery } from '@tanstack/react-query';
import { useNavigate, useParams } from '@tanstack/react-router';
import { meQuery, postQuery, useSavePost } from '../queries.js';

export default function Editor() {
  const { postId } = useParams({ strict: false });
  const { data: user } = useQuery(meQuery);
  const { data: post, isPending, error } = useQuery({ ...postQuery(postId), enabled: Boolean(postId) });

  if (!postId) return <PostForm />;
  if (isPending) return <p className="status">Loading…</p>;
  if (error) return <p className="status status--error">{error.message}</p>;
  if (post.authorId !== user?.id) return <p className="status status--error">You can only edit your own posts.</p>;

  // key resets the form's default values when the post changes
  return <PostForm key={post.id} post={post} />;
}

function PostForm({ post }) {
  const navigate = useNavigate();
  const save = useSavePost(post?.id);

  const onSubmit = (event) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    // Checkboxes and an empty file input need explicit values
    form.set('isPublished', String(form.has('isPublished')));
    if (!form.get('image').size) form.delete('image');
    save.mutate(form, { onSuccess: () => navigate({ to: '/dashboard' }) });
  };

  return (
    <form className="form form--wide" onSubmit={onSubmit}>
      <h1 className="page__title">{post ? 'Edit post' : 'New post'}</h1>
      <label className="form__field">
        <span className="form__label">Title</span>
        <input className="form__input" name="title" defaultValue={post?.title} maxLength={150} required />
      </label>
      <label className="form__field">
        <span className="form__label">Body</span>
        <textarea className="form__input form__input--textarea" name="body" defaultValue={post?.body} required />
      </label>
      {post?.imageUrl && (
        <>
          <img className="form__preview" src={post.imageUrl} alt="Current image" />
          <label className="form__check">
            <input type="checkbox" name="removeImage" value="true" />
            Remove this image
          </label>
        </>
      )}
      <label className="form__field">
        <span className="form__label">{post?.imageUrl ? 'Replace image' : 'Image (optional)'}</span>
        <input type="file" name="image" accept="image/jpeg,image/png,image/gif,image/webp" />
      </label>
      <label className="form__check">
        <input type="checkbox" name="isPublished" defaultChecked={post?.isPublished ?? true} />
        Visible to everyone
      </label>
      {save.error && <p className="form__error" role="alert">{save.error.message}</p>}
      <button className="button" disabled={save.isPending}>{post ? 'Update post' : 'Publish'}</button>
    </form>
  );
}
