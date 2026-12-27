const format = (value) =>
  new Date(value).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });

export default function PostMeta({ post }) {
  const edited = new Date(post.updatedAt) > new Date(post.createdAt);

  return (
    <p className="meta">
      <span className="meta__item">By {post.author}</span>
      <span className="meta__item">
        Posted <time dateTime={post.createdAt}>{format(post.createdAt)}</time>
      </span>
      {edited && (
        <span className="meta__item">
          Edited <time dateTime={post.updatedAt}>{format(post.updatedAt)}</time>
        </span>
      )}
    </p>
  );
}
