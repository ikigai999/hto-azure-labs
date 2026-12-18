<?php
	// Адрес сайта: /myshop на локальном сервере, пустой путь в Azure.
    $basePath = str_replace('\\', '/', dirname($_SERVER['SCRIPT_NAME'] ?? '/index.php'));
    if ($basePath === '/' || $basePath === '.') {
        $basePath = '';
    }
    define("baseaddress", rtrim($basePath, '/'));
	try
	{
		require_once 'core/model.php';
		require_once 'core/view.php';
		require_once 'core/controller.php';
		require_once 'core/route.php';
		
		Route::start();
	}
	catch (Exception $e) 
	{
   	echo 'Caught exception: ',  $e->getMessage(), "\n";
	}
?>
