<?phpclass Model_Main extends Model{	private static $PDO;	public function __construct()	{		require_once "application/core/constant.php";		Model_Main::$PDO = new PDO(
    "mysql:host=".dbhost.";port=3306;dbname=".dbname.";charset=utf8mb4",
    dbuser,
    dbpass,
    strpos(dbhost, ".mysql.database.azure.com") !== false
        ? [
            PDO::MYSQL_ATTR_SSL_CA => "/etc/ssl/certs/ca-certificates.crt",
            PDO::MYSQL_ATTR_SSL_VERIFY_SERVER_CERT => true
          ]
        : []
);	}	public function get_data()	{			$select="SELECT id, title, description, cost_price as price FROM tovar ORDER BY id DESC LIMIT 6";		$PDOStatement = Model_Main::$PDO->prepare($select);		$PDOStatement->execute();		return $PDOStatement->fetchAll(PDO::FETCH_BOTH);	}	public static function get_photo($id)	{		$select="SELECT photo FROM tovar where id = :id";		$PDOStatement = Model_Main::$PDO->prepare($select);		$PDOStatement->bindParam(':id', $id, PDO::PARAM_INT);		$PDOStatement->execute();		$photo = $PDOStatement->fetch();		return "<img alt='##title##' title='##title##' src='data:image/*;base64,".base64_encode($photo['photo'])."' />";	}}?>