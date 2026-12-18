<?phpclass Model_Contact extends Model{	private static $PDO;	public function __construct()	{		require_once "application/core/constant.php";		Model_Contact::$PDO = new PDO(
    "mysql:host=".dbhost.";port=3306;dbname=".dbname.";charset=utf8mb4",
    dbuser,
    dbpass,
    strpos(dbhost, ".mysql.database.azure.com") !== false
        ? [
            PDO::MYSQL_ATTR_SSL_CA => "/etc/ssl/certs/ca-certificates.crt",
            PDO::MYSQL_ATTR_SSL_VERIFY_SERVER_CERT => true
          ]
        : []
);	}	public function get_data()	{			$select="SELECT contact_type.title, contact.contact FROM contact LEFT JOIN contact_type ON contact.type=contact_type.id";		$PDOStatement = Model_Contact::$PDO->prepare($select);		$PDOStatement->execute();		return $PDOStatement->fetchAll(PDO::FETCH_BOTH);	}}?>